using System.Globalization;
using System.Text;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace CertifBuddy.Core;

public sealed class DeckV2Parser
{
    public const int MaximumSourceSizeBytes = 50 * 1024 * 1024;
    public const int MaximumCompiledSizeBytes = 50 * 1024 * 1024;
    public const int MaximumCards = 5000;
    public const int MaximumElementsPerCard = 100;
    public const int MaximumOptionsPerControl = 100;
    public const int MaximumFieldCharacters = 100_000;
    public const int MaximumImageBytes = 4 * 1024 * 1024;
    public const long MaximumTotalImageBytes = 50L * 1024 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public DeckV2 Parse(ReadOnlySpan<byte> yamlUtf8, string imageDirectory, bool validateBusiness = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imageDirectory);
        if (yamlUtf8.Length > MaximumSourceSizeBytes)
        {
            throw new DeckSourceException("$", null, "le fichier YAML dépasse 50 Mio");
        }

        string yaml;
        try
        {
            yaml = StrictUtf8.GetString(yamlUtf8);
        }
        catch (DecoderFallbackException exception)
        {
            throw new DeckSourceException("$", null, $"UTF-8 invalide : {exception.Message}");
        }

        try
        {
            CheckYamlEvents(yaml);
            var stream = new YamlStream();
            using var reader = new StringReader(yaml);
            stream.Load(reader);
            if (stream.Documents.Count != 1)
            {
                throw new DeckSourceException("$", null, "un document YAML unique est attendu");
            }

            var root = stream.Documents[0].RootNode;
            RejectAliasesAndTags(root);
            return ReadDeck(root, imageDirectory, validateBusiness);
        }
        catch (DeckSourceException)
        {
            throw;
        }
        catch (YamlException exception)
        {
            throw new DeckSourceException(
                "$",
                checked((int)exception.Start.Line + 1),
                $"syntaxe YAML invalide : {exception.Message}");
        }
        catch (InvalidDataException exception)
        {
            throw new DeckSourceException("$", null, exception.Message);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or ArgumentException)
        {
            throw new DeckSourceException("$", null, $"source YAML invalide : {exception.Message}");
        }
    }

    public DeckV2 CompileFile(string yamlPath, string imageDirectory, bool validateBusiness = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(yamlPath);
        try
        {
            using var stream = new FileStream(
                yamlPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
            if (stream.Length > MaximumSourceSizeBytes)
            {
                throw new DeckSourceException("$", null, "le fichier YAML dépasse 50 Mio");
            }

            var bytes = new byte[checked((int)stream.Length)];
            stream.ReadExactly(bytes);
            return Parse(bytes, imageDirectory, validateBusiness);
        }
        catch (DeckSourceException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            throw new DeckSourceException("$", null, $"fichier YAML illisible : {exception.Message}");
        }
    }

    private static DeckV2 ReadDeck(YamlNode root, string imageDirectory, bool validateBusiness)
    {
        var mapping = RequireMapping(root, "$");
        EnsureKnownProperties(mapping, ["schemaVersion", "uid", "title", "language", "cards"], "$");
        var version = ReadInteger(Required(mapping, "schemaVersion", "$"), "$.schemaVersion");
        if (version != 2)
        {
            throw Invalid("$.schemaVersion", "la version attendue est 2", mapping);
        }

        var title = ReadRequiredString(Required(mapping, "title", "$"), "$.title");
        if (string.IsNullOrWhiteSpace(title))
        {
            throw Invalid("$.title", "le titre ne peut pas être vide", mapping);
        }

        var deckUid = ReadUid(mapping, "$", "deck");
        var language = OptionalString(mapping, "language", "$");
        if (language is not null
            && (CountCharacters(language) is < 2 or > 255
                || !PackageImportParser.IsValidLanguageTag(language)))
        {
            throw Invalid("$.language", "la balise BCP 47 est invalide", mapping);
        }

        var cardsNode = RequireSequence(Required(mapping, "cards", "$"), "$.cards");
        if (cardsNode.Children.Count is < 1 or > MaximumCards)
        {
            throw Invalid("$.cards", $"le deck doit contenir de 1 à {MaximumCards} cartes", cardsNode);
        }

        var imageRoot = GetImageRoot(imageDirectory);
        var totalImageBytes = 0L;
        var cardUids = new HashSet<string>(StringComparer.Ordinal);
        var cards = new List<DeckCardV2>(cardsNode.Children.Count);
        for (var index = 0; index < cardsNode.Children.Count; index++)
        {
            var path = $"$.cards[{index}]";
            var card = ReadCard(cardsNode.Children[index], path, imageRoot, ref totalImageBytes, validateBusiness);
            if (!cardUids.Add(card.Uid))
            {
                throw Invalid($"{path}.uid", "UID de carte dupliqué dans le deck", cardsNode.Children[index]);
            }

            cards.Add(card);
        }

        return new DeckV2(deckUid, title, language, cards);
    }

    private static DeckCardV2 ReadCard(
        YamlNode node,
        string path,
        string imageRoot,
        ref long totalImageBytes,
        bool validateBusiness)
    {
        var mapping = RequireMapping(node, path);
        EnsureKnownProperties(
            mapping,
            ["uid", "instructions", "question", "answer", "elements", "tags"],
            path);

        var uid = ReadUid(mapping, path, "card");
        var instructions = OptionalString(mapping, "instructions", path);
        var question = OptionalString(mapping, "question", path);
        var answer = OptionalString(mapping, "answer", path);
        ValidateFieldLength(instructions, $"{path}.instructions", mapping);
        ValidateFieldLength(question, $"{path}.question", mapping);
        ValidateFieldLength(answer, $"{path}.answer", mapping);

        var elements = ReadElements(mapping, path, imageRoot, ref totalImageBytes);
        var tags = ReadTags(mapping, path);
        (question, answer) = ValidateCardContent(
            path,
            question,
            answer,
            instructions,
            elements,
            mapping,
            validateBusiness);

        return new DeckCardV2(uid, instructions, question, answer, elements, tags);
    }

    private static IReadOnlyList<DeckElementV2> ReadElements(
        YamlMappingNode card,
        string cardPath,
        string imageRoot,
        ref long totalImageBytes)
    {
        if (!TryGet(card, "elements", out var elementsNode))
        {
            return Array.Empty<DeckElementV2>();
        }

        var sequence = RequireSequence(elementsNode, $"{cardPath}.elements");
        if (sequence.Children.Count > MaximumElementsPerCard)
        {
            throw Invalid(
                $"{cardPath}.elements",
                $"une carte ne peut pas contenir plus de {MaximumElementsPerCard} éléments",
                sequence);
        }

        var elements = new List<DeckElementV2>(sequence.Children.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < sequence.Children.Count; index++)
        {
            var path = $"{cardPath}.elements[{index}]";
            var mapping = RequireMapping(sequence.Children[index], path);
            var kindText = ReadRequiredString(Required(mapping, "kind", path), $"{path}.kind");
            var id = NormalizeId(
                ReadRequiredString(Required(mapping, "id", path), $"{path}.id"),
                $"{path}.id",
                mapping);
            if (!ids.Add(id))
            {
                throw Invalid($"{path}.id", "identifiant d’élément dupliqué sans distinction de casse", mapping);
            }

            var sectionText = ReadRequiredString(Required(mapping, "section", path), $"{path}.section");
            var section = sectionText switch
            {
                "question" => DeckSection.Question,
                "answer" => DeckSection.Answer,
                _ => throw Invalid($"{path}.section", "la valeur doit être question ou answer", mapping)
            };

            switch (kindText)
            {
                case "image":
                {
                    EnsureKnownProperties(mapping, ["id", "kind", "section", "asset", "alt"], path);
                    var asset = ReadRequiredString(Required(mapping, "asset", path), $"{path}.asset");
                    var alt = OptionalString(mapping, "alt", path);
                    var imageData = ReadImage(imageRoot, asset, $"{path}.asset", mapping);
                    totalImageBytes += imageData.Length;
                    if (totalImageBytes > MaximumTotalImageBytes)
                    {
                        throw Invalid(path, "les images cumulées dépassent 50 Mio", mapping);
                    }

                    elements.Add(new DeckImageV2(id, section, asset, alt, imageData));
                    break;
                }
                case "checkbox":
                {
                    EnsureKnownProperties(mapping, ["id", "kind", "section", "label", "expected"], path);
                    if (section != DeckSection.Question)
                    {
                        throw Invalid($"{path}.section", "un contrôle doit être rattaché à question", mapping);
                    }

                    var label = ReadNonEmptyString(Required(mapping, "label", path), $"{path}.label");
                    var expected = OptionalBoolean(mapping, "expected", path);
                    elements.Add(new DeckCheckboxV2(id, label, expected));
                    break;
                }
                case "radio":
                case "select":
                {
                    EnsureKnownProperties(mapping, ["id", "kind", "section", "label", "options", "expected"], path);
                    if (section != DeckSection.Question)
                    {
                        throw Invalid($"{path}.section", "un contrôle doit être rattaché à question", mapping);
                    }

                    var label = OptionalString(mapping, "label", path);
                    if (label is not null && string.IsNullOrWhiteSpace(label))
                    {
                        label = null;
                    }

                    var optionsNode = RequireSequence(
                        Required(mapping, "options", path),
                        $"{path}.options");
                    if (optionsNode.Children.Count is < 2 or > MaximumOptionsPerControl)
                    {
                        throw Invalid(
                            $"{path}.options",
                            $"un contrôle doit contenir de 2 à {MaximumOptionsPerControl} options",
                            optionsNode);
                    }

                    var options = ReadOptions(optionsNode, path);
                    var expected = OptionalId(mapping, "expected", path);
                    if (expected is not null
                        && !options.Any(option => string.Equals(option.Id, expected, StringComparison.Ordinal)))
                    {
                        throw Invalid($"{path}.expected", "l’option attendue n’existe pas", mapping);
                    }

                    elements.Add(new DeckChoiceControlV2(
                        id,
                        kindText == "radio" ? DeckElementKind.Radio : DeckElementKind.Select,
                        label,
                        options,
                        expected));
                    break;
                }
                default:
                    throw Invalid($"{path}.kind", "type d’élément inconnu", mapping);
            }
        }

        return elements;
    }

    private static IReadOnlyList<DeckOptionV2> ReadOptions(YamlSequenceNode sequence, string elementPath)
    {
        var result = new List<DeckOptionV2>(sequence.Children.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < sequence.Children.Count; index++)
        {
            var path = $"{elementPath}.options[{index}]";
            var mapping = RequireMapping(sequence.Children[index], path);
            EnsureKnownProperties(mapping, ["id", "label"], path);
            var id = NormalizeId(
                ReadRequiredString(Required(mapping, "id", path), $"{path}.id"),
                $"{path}.id",
                mapping);
            if (!ids.Add(id))
            {
                throw Invalid($"{path}.id", "identifiant d’option dupliqué sans distinction de casse", mapping);
            }

            var label = ReadNonEmptyString(Required(mapping, "label", path), $"{path}.label");
            result.Add(new DeckOptionV2(id, label));
        }

        return result;
    }

    private static IReadOnlyList<string> ReadTags(YamlMappingNode card, string path)
    {
        if (!TryGet(card, "tags", out var tagsNode))
        {
            return Array.Empty<string>();
        }

        var sequence = RequireSequence(tagsNode, $"{path}.tags");
        if (sequence.Children.Count > CardContentValidator.MaximumTagsPerCard)
        {
            throw Invalid(
                $"{path}.tags",
                $"au plus {CardContentValidator.MaximumTagsPerCard} tags sont autorisés",
                sequence);
        }

        var tags = new List<string>(sequence.Children.Count);
        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < sequence.Children.Count; index++)
        {
            var tagPath = $"{path}.tags[{index}]";
            var tag = ReadNonEmptyString(sequence.Children[index], tagPath).Trim();
            if (CountCharacters(tag) > 64)
            {
                throw Invalid(tagPath, "un tag ne peut pas dépasser 64 caractères", sequence.Children[index]);
            }

            if (unique.Add(tag))
            {
                tags.Add(tag);
            }
        }

        return tags;
    }

    private static (string? Question, string? Answer) ValidateCardContent(
        string path,
        string? question,
        string? answer,
        string? instructions,
        IReadOnlyList<DeckElementV2> elements,
        YamlNode source,
        bool validateBusiness)
    {
        var elementsById = elements.ToDictionary(element => element.Id, StringComparer.Ordinal);
        var referencedIds = new HashSet<string>(StringComparer.Ordinal);
        var normalizedQuestion = NormalizeReferences(
            question,
            $"{path}.question",
            DeckSection.Question,
            elementsById,
            referencedIds,
            source);
        var normalizedAnswer = NormalizeReferences(
            answer,
            $"{path}.answer",
            DeckSection.Answer,
            elementsById,
            referencedIds,
            source);

        if (instructions is not null)
        {
            ValidateNoElementReferences(instructions, $"{path}.instructions", source);
        }

        var explicitQuestion = HasVisibleText(normalizedQuestion)
            || elements.Any(element => element.Section == DeckSection.Question);
        if (validateBusiness && !explicitQuestion)
        {
            throw Invalid($"{path}.question", "la question composée est vide", source);
        }

        var explicitAnswer = HasVisibleText(normalizedAnswer)
            || elements.Any(element => element is DeckImageV2 { Section: DeckSection.Answer });
        var controls = elements
            .Where(element => element is DeckCheckboxV2 or DeckChoiceControlV2)
            .ToArray();
        var answerCanBeGenerated = controls.Length > 0 && controls.All(HasExpectedAnswer);
        if (validateBusiness && !explicitAnswer && !answerCanBeGenerated)
        {
            throw Invalid($"{path}.answer", "la réponse composée est vide et ne peut pas être générée", source);
        }

        return (normalizedQuestion, normalizedAnswer);
    }

    private static bool HasExpectedAnswer(DeckElementV2 element) =>
        element switch
        {
            DeckCheckboxV2 checkbox => checkbox.Expected.HasValue,
            DeckChoiceControlV2 control => control.Expected is not null,
            _ => true
        };

    private static string? NormalizeReferences(
        string? content,
        string path,
        DeckSection section,
        IReadOnlyDictionary<string, DeckElementV2> elements,
        HashSet<string> referencedIds,
        YamlNode source)
    {
        if (content is null)
        {
            return null;
        }

        var result = new StringBuilder(content.Length);
        var offset = 0;
        foreach (var token in ReadMarkdown(content, path, source)
            .Where(token => token.Kind == DeckMarkdownKind.Reference))
        {
            var idText = token.Value;
            var id = NormalizeId(idText, path, source);
            if (!elements.TryGetValue(id, out var element))
            {
                throw Invalid(path, $"la référence « {idText} » ne correspond à aucun élément", source);
            }

            if (element.Section != section)
            {
                throw Invalid(path, $"la référence « {idText} » est dans la mauvaise section", source);
            }

            if (!referencedIds.Add(id))
            {
                throw Invalid(path, $"l’élément « {idText} » est référencé plusieurs fois", source);
            }

            result.Append(content.AsSpan(offset, token.Start - offset));
            result.Append("{{").Append(id).Append("}}");
            offset = token.Start + token.Length;
        }

        result.Append(content.AsSpan(offset));
        return result.ToString();
    }

    private static void ValidateNoElementReferences(string content, string path, YamlNode source)
    {
        if (ReadMarkdown(content, path, source).Any(token => token.Kind == DeckMarkdownKind.Reference))
        {
            throw Invalid(path, "les consignes ne peuvent pas insérer d’éléments", source);
        }
    }

    private static IReadOnlyList<DeckMarkdownToken> ReadMarkdown(string content, string path, YamlNode source)
    {
        try
        {
            return DeckMarkdown.Parse(content);
        }
        catch (InvalidDataException exception)
        {
            throw Invalid(path, exception.Message, source);
        }
    }

    private static bool HasVisibleText(string? content) => DeckMarkdown.HasVisibleText(content);

    private static byte[] ReadImage(
        string imageRoot,
        string assetName,
        string path,
        YamlNode source)
    {
        if (string.IsNullOrWhiteSpace(assetName)
            || assetName.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
            || assetName.StartsWith("https:", StringComparison.OrdinalIgnoreCase)
            || Path.IsPathRooted(assetName)
            || assetName.Contains(':'))
        {
            throw Invalid(path, "l’image doit être un chemin relatif local", source);
        }

        var segments = assetName.Replace('\\', '/').Split('/');
        if (segments.Any(segment => segment is "" or "." or ".."))
        {
            throw Invalid(path, "le chemin d’image doit rester dans le dossier autorisé", source);
        }

        var current = imageRoot;
        for (var index = 0; index < segments.Length; index++)
        {
            current = Path.Combine(current, segments[index]);
            var isLast = index == segments.Length - 1;
            FileSystemInfo fileSystemInfo = isLast
                ? new FileInfo(current)
                : new DirectoryInfo(current);
            if (!fileSystemInfo.Exists)
            {
                throw Invalid(path, "le fichier image est introuvable", source);
            }

            if ((fileSystemInfo.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw Invalid(path, "les liens symboliques dans le chemin d’image sont interdits", source);
            }
        }

        var file = new FileInfo(current);
        if (!string.Equals(file.Extension, ".png", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(file.Extension, ".jpg", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(file.Extension, ".jpeg", StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid(path, "seuls les formats PNG et JPEG sont pris en charge", source);
        }

        if (file.Length is < 1 or > MaximumImageBytes)
        {
            throw Invalid(path, "une image est limitée à 4 Mio", source);
        }

        var data = LocalFilePaths.ReadAllBytes(file.FullName, MaximumImageBytes);
        var validationError = CardImageValidator.GetValidationError(data);
        if (validationError is not null)
        {
            throw Invalid(path, validationError, source);
        }

        return data;
    }

    private static string GetImageRoot(string path)
    {
        var root = Path.GetFullPath(path);
        var directory = new DirectoryInfo(root);
        if (!directory.Exists)
        {
            throw new DeckSourceException("$.elements", null, "le dossier d’images est introuvable");
        }

        LocalFilePaths.RejectLinks(root);

        return root;
    }

    private static string ReadUid(YamlMappingNode mapping, string path, string kind)
    {
        var uidPath = $"{path}.uid";
        if (!TryGet(mapping, "uid", out var node))
        {
            return Guid.NewGuid().ToString("D");
        }

        var value = ReadRequiredString(node, uidPath);
        if (!Guid.TryParse(value, out var uid))
        {
            throw Invalid(uidPath, $"l’UID du {kind} doit être un GUID", node);
        }

        return uid.ToString("D");
    }

    private static string NormalizeId(string value, string path, YamlNode source)
    {
        if (value.Length == 0
            || !IsAsciiAlphaNumeric(value[0])
            || !IsAsciiAlphaNumeric(value[^1])
            || value.Any(character => !IsAsciiAlphaNumeric(character) && character is not ('_' or '-')))
        {
            throw Invalid(path, "l’identifiant doit commencer et finir par une lettre ASCII ou un chiffre", source);
        }

        return value.ToUpperInvariant();
    }

    private static bool IsAsciiAlphaNumeric(char value) =>
        value is >= 'a' and <= 'z'
            or >= 'A' and <= 'Z'
            or >= '0' and <= '9';

    private static void EnsureKnownProperties(
        YamlMappingNode mapping,
        string[] allowed,
        string path)
    {
        foreach (var (keyNode, _) in mapping.Children)
        {
            if (keyNode is not YamlScalarNode { Value: { } key })
            {
                throw Invalid(path, "les noms de propriétés doivent être des chaînes simples", keyNode);
            }

            if (!allowed.Contains(key))
            {
                throw Invalid($"{path}.{key}", "propriété inconnue", keyNode);
            }
        }
    }

    private static YamlNode Required(YamlMappingNode mapping, string property, string path) =>
        TryGet(mapping, property, out var value)
            ? value
            : throw Invalid($"{path}.{property}", "champ obligatoire absent", mapping);

    private static bool TryGet(YamlMappingNode mapping, string property, out YamlNode value)
    {
        foreach (var (key, node) in mapping.Children)
        {
            if (key is YamlScalarNode { Value: { } keyValue }
                && string.Equals(keyValue, property, StringComparison.Ordinal))
            {
                value = node;
                return true;
            }
        }

        value = null!;
        return false;
    }

    private static YamlMappingNode RequireMapping(YamlNode node, string path) =>
        node as YamlMappingNode
        ?? throw Invalid(path, "un objet YAML est attendu", node);

    private static YamlSequenceNode RequireSequence(YamlNode node, string path) =>
        node as YamlSequenceNode
        ?? throw Invalid(path, "une liste YAML est attendue", node);

    private static string ReadRequiredString(YamlNode node, string path)
    {
        if (node is not YamlScalarNode scalar || IsNull(scalar))
        {
            throw Invalid(path, "une chaîne est attendue", node);
        }

        if (IsNonStringScalar(scalar))
        {
            throw Invalid(path, "une chaîne est attendue (utiliser des guillemets pour un nombre ou booléen)", node);
        }

        return scalar.Value ?? string.Empty;
    }

    private static string ReadNonEmptyString(YamlNode node, string path)
    {
        var value = ReadRequiredString(node, path);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw Invalid(path, "la chaîne ne peut pas être vide ou blanche", node);
        }

        ValidateFieldLength(value, path, node);
        return value;
    }

    private static string? OptionalString(YamlMappingNode mapping, string property, string path)
    {
        if (!TryGet(mapping, property, out var node) || node is YamlScalarNode scalar && IsNull(scalar))
        {
            return null;
        }

        if (node is not YamlScalarNode value)
        {
            throw Invalid($"{path}.{property}", "une chaîne est attendue", node);
        }

        return ReadRequiredString(value, $"{path}.{property}");
    }

    private static bool? OptionalBoolean(YamlMappingNode mapping, string property, string path)
    {
        if (!TryGet(mapping, property, out var node))
        {
            return null;
        }

        if (node is YamlScalarNode { Style: ScalarStyle.Plain } scalar
            && string.Equals(scalar.Value, "true", StringComparison.Ordinal))
        {
            return true;
        }

        if (node is YamlScalarNode { Style: ScalarStyle.Plain, Value: "false" })
        {
            return false;
        }

        throw Invalid($"{path}.{property}", "une valeur booléenne true ou false est attendue", node);
    }

    private static string? OptionalId(YamlMappingNode mapping, string property, string path)
    {
        if (!TryGet(mapping, property, out var node))
        {
            return null;
        }

        return NormalizeId(ReadRequiredString(node, $"{path}.{property}"), $"{path}.{property}", node);
    }

    private static int ReadInteger(YamlNode node, string path)
    {
        if (node is YamlScalarNode { Style: ScalarStyle.Plain, Value: { } text }
            && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        throw Invalid(path, "un entier YAML est attendu", node);
    }

    private static bool IsNull(YamlScalarNode scalar) =>
        scalar.Value is null
        || scalar.Style == ScalarStyle.Plain
            && (scalar.Value.Length == 0
                || scalar.Value == "~"
                || string.Equals(scalar.Value, "null", StringComparison.OrdinalIgnoreCase));

    private static bool IsNonStringScalar(YamlScalarNode scalar) =>
        scalar.Style == ScalarStyle.Plain
        && (bool.TryParse(scalar.Value, out _)
            || double.TryParse(scalar.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out _));

    private static void CheckYamlEvents(string yaml)
    {
        using var reader = new StringReader(yaml);
        var parser = new Parser(reader);
        var depth = 0;
        while (parser.MoveNext())
        {
            var current = parser.Current!;
            var line = checked((int)current.Start.Line + 1);
            if (current is AnchorAlias)
            {
                throw new DeckSourceException("$", line, "les alias YAML ne sont pas pris en charge");
            }

            if (current is NodeEvent node && !node.Tag.IsEmpty)
            {
                throw new DeckSourceException("$", line, "les tags YAML explicites ne sont pas pris en charge");
            }

            if (current is MappingStart or SequenceStart && ++depth > 64)
            {
                throw new DeckSourceException("$", line, "la profondeur YAML dépasse 64");
            }

            if (current is MappingEnd or SequenceEnd)
            {
                depth--;
            }
        }
    }

    private static void ValidateFieldLength(string? value, string path, YamlNode source)
    {
        if (value is not null && CountCharacters(value) > MaximumFieldCharacters)
        {
            throw Invalid(path, $"un champ ne peut pas dépasser {MaximumFieldCharacters} caractères", source);
        }
    }

    private static int CountCharacters(string value) => value.EnumerateRunes().Count();

    private static DeckSourceException Invalid(string path, string detail, YamlNode source) =>
        new(path, checked((int)source.Start.Line + 1), detail);

    private static void RejectAliasesAndTags(YamlNode root)
    {
        var seen = new HashSet<YamlNode>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<YamlNode>();
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            if (!seen.Add(node))
            {
                throw Invalid("$", "les alias YAML ne sont pas pris en charge", node);
            }

            if (!node.Tag.IsEmpty)
            {
                throw Invalid("$", "les tags YAML explicites ne sont pas pris en charge", node);
            }

            if (node is YamlMappingNode mapping)
            {
                foreach (var (key, value) in mapping.Children)
                {
                    pending.Push(key);
                    pending.Push(value);
                }
            }
            else if (node is YamlSequenceNode sequence)
            {
                foreach (var child in sequence.Children)
                {
                    pending.Push(child);
                }
            }
        }
    }
}
