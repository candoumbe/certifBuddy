using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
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
            throw new DeckSourceException("$", null, "le fichier YAML dépasse 50 Mio", "YAML_TOO_LARGE");
        }

        string yaml;
        try
        {
            yaml = StrictUtf8.GetString(yamlUtf8);
        }
        catch (DecoderFallbackException exception)
        {
            throw new DeckSourceException("$", null, $"UTF-8 invalide : {exception.Message}", "YAML_INVALID_UTF8");
        }

        try
        {
            CheckYamlEvents(yaml);
            var stream = new YamlStream();
            using var reader = new StringReader(yaml);
            stream.Load(reader);
            if (stream.Documents.Count != 1)
            {
                throw new DeckSourceException("$", null, "un document YAML unique est attendu", "YAML_SYNTAX_INVALID");
            }

            var root = stream.Documents[0].RootNode;
            RejectAliasesAndTags(root);
            try
            {
                return ReadDeck(root, imageDirectory, validateBusiness);
            }
            catch (DeckSourceException exception)
            {
                AddSourceContext(exception, root);
                throw;
            }
        }
        catch (DeckSourceException)
        {
            throw;
        }
        catch (YamlException exception)
        {
            throw new DeckSourceException(
                "$",
                checked((int)exception.Start.Line),
                $"syntaxe YAML invalide : {exception.Message}", "YAML_SYNTAX_INVALID",
                checked((int)exception.Start.Column));
        }
        catch (InvalidDataException exception)
        {
            throw new DeckSourceException("$", null, exception.Message,
                DeckDiagnostics.Get(exception)?.Code ?? "YAML_STRUCTURE_INVALID");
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
                throw new DeckSourceException("$", null, "le fichier YAML dépasse 50 Mio", "YAML_TOO_LARGE");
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
            throw new DeckSourceException("$", null, $"fichier YAML illisible : {exception.Message}",
                exception is FileNotFoundException or DirectoryNotFoundException ? "INPUT_NOT_FOUND" : "INPUT_READ_FAILED");
        }
    }

    private static DeckV2 ReadDeck(YamlNode root, string imageDirectory, bool validateBusiness)
    {
        var mapping = RequireMapping(root, "$");
        EnsureKnownProperties(mapping, ["schemaVersion", "uid", "title", "language", "cards"], "$");
        var version = ReadInteger(Required(mapping, "schemaVersion", "$"), "$.schemaVersion");
        if (version != 2)
        {
            throw Invalid("$.schemaVersion", "la version attendue est 2", mapping, "SCHEMA_VERSION_UNSUPPORTED");
        }

        var title = ReadRequiredString(Required(mapping, "title", "$"), "$.title");
        if (string.IsNullOrWhiteSpace(title))
        {
            throw Invalid("$.title", "le titre ne peut pas être vide", mapping, "DECK_TITLE_INVALID");
        }

        var deckUid = ReadUid(mapping, "$");
        var language = OptionalString(mapping, "language", "$");
        if (language is not null
            && (CountCharacters(language) is < 2 or > 255
                || !LanguageTagValidator.IsValid(language)))
        {
            throw Invalid("$.language", "la balise BCP 47 est invalide", mapping, "DECK_LANGUAGE_INVALID");
        }

        var cardsNode = RequireSequence(Required(mapping, "cards", "$"), "$.cards");
        if (cardsNode.Children.Count is < 1 or > MaximumCards)
        {
            throw Invalid("$.cards", $"le deck doit contenir de 1 à {MaximumCards} cartes", cardsNode, "DECK_CARD_COUNT_INVALID");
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
                throw Invalid($"{path}.uid", "UID de carte dupliqué dans le deck", cardsNode.Children[index], "UID_DUPLICATE");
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

        var uid = ReadUid(mapping, path);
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
                sequence, "ELEMENT_COUNT_INVALID");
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
                throw Invalid($"{path}.id", "identifiant d’élément dupliqué sans distinction de casse", mapping, "IDENTIFIER_DUPLICATE");
            }

            var sectionText = ReadRequiredString(Required(mapping, "section", path), $"{path}.section");
            var section = sectionText switch
            {
                "question" => DeckSection.Question,
                "answer" => DeckSection.Answer,
                _ => throw Invalid($"{path}.section", "la valeur doit être question ou answer", mapping, "ELEMENT_SECTION_INVALID")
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
                        throw Invalid(path, "les images cumulées dépassent 50 Mio", mapping, "IMAGE_TOTAL_SIZE_EXCEEDED");
                    }

                    elements.Add(new DeckImageV2(id, section, asset, alt, imageData));
                    break;
                }
                case "checkbox":
                {
                    EnsureKnownProperties(mapping, ["id", "kind", "section", "label", "expected"], path);
                    if (section != DeckSection.Question)
                    {
                        throw Invalid($"{path}.section", "un contrôle doit être rattaché à question", mapping, "ELEMENT_SECTION_INVALID");
                    }

                    var label = ReadNonEmptyString(Required(mapping, "label", path), $"{path}.label");
                    var expected = OptionalBoolean(mapping, "expected", path);
                    elements.Add(new DeckCheckboxV2(id, label, expected));
                    break;
                }
                case "radio":
                case "select":
                {
                    EnsureKnownProperties(mapping, kindText == "radio"
                        ? ["id", "kind", "section", "label", "options", "expected", "layout"]
                        : ["id", "kind", "section", "label", "options", "expected"], path);
                    var layout = OptionalString(mapping, "layout", path) switch
                    {
                        null or "stacked" => DeckRadioLayout.Stacked,
                        "inline" => DeckRadioLayout.Inline,
                        _ => throw Invalid($"{path}.layout", "la valeur doit être stacked ou inline", mapping, "ELEMENT_INVALID")
                    };
                    if (section != DeckSection.Question)
                    {
                        throw Invalid($"{path}.section", "un contrôle doit être rattaché à question", mapping, "ELEMENT_SECTION_INVALID");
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
                            optionsNode, "OPTION_COUNT_INVALID");
                    }

                    var options = ReadOptions(optionsNode, path);
                    var expected = OptionalId(mapping, "expected", path);
                    if (expected is not null
                        && !options.Any(option => string.Equals(option.Id, expected, StringComparison.Ordinal)))
                    {
                        throw Invalid($"{path}.expected", "l’option attendue n’existe pas", mapping, "EXPECTED_OPTION_UNKNOWN");
                    }

                    elements.Add(new DeckChoiceControlV2(
                        id,
                        kindText == "radio" ? DeckElementKind.Radio : DeckElementKind.Select,
                        label,
                        options,
                        expected,
                        layout));
                    break;
                }
                default:
                    throw Invalid($"{path}.kind", "type d’élément inconnu", mapping, "ELEMENT_KIND_UNSUPPORTED");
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
                throw Invalid($"{path}.id", "identifiant d’option dupliqué sans distinction de casse", mapping, "IDENTIFIER_DUPLICATE");
            }

            var label = ReadNonEmptyString(Required(mapping, "label", path, "OPTION_LABEL_INVALID"),
                $"{path}.label", "OPTION_LABEL_INVALID");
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

        var sequence = RequireSequence(tagsNode, $"{path}.tags", "TAG_INVALID");
        if (sequence.Children.Count > CardContentValidator.MaximumTagsPerCard)
        {
            throw Invalid(
                $"{path}.tags",
                $"au plus {CardContentValidator.MaximumTagsPerCard} tags sont autorisés",
                sequence, "TAG_INVALID");
        }

        var tags = new List<string>(sequence.Children.Count);
        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < sequence.Children.Count; index++)
        {
            var tagPath = $"{path}.tags[{index}]";
            var tag = ReadNonEmptyString(sequence.Children[index], tagPath, "TAG_INVALID").Trim();
            if (CountCharacters(tag) > 64)
            {
                throw Invalid(tagPath, "un tag ne peut pas dépasser 64 caractères", sequence.Children[index], "TAG_INVALID");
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
            throw Invalid($"{path}.question", "la question composée est vide", source, "QUESTION_EMPTY");
        }

        var explicitAnswer = HasVisibleText(normalizedAnswer)
            || elements.Any(element => element is DeckImageV2 { Section: DeckSection.Answer });
        var controls = elements
            .Where(element => element is DeckCheckboxV2 or DeckChoiceControlV2)
            .ToArray();
        var answerCanBeGenerated = controls.Length > 0 && controls.All(HasExpectedAnswer);
        if (validateBusiness && !explicitAnswer && !answerCanBeGenerated)
        {
            throw Invalid($"{path}.answer", "la réponse composée est vide et ne peut pas être générée", source, "ANSWER_UNAVAILABLE");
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
            var id = NormalizeId(idText, path, source, "MARKDOWN_REFERENCE_MALFORMED");
            if (!elements.TryGetValue(id, out var element))
            {
                throw Invalid(path, $"la référence « {idText} » ne correspond à aucun élément", source, "REFERENCE_UNKNOWN");
            }

            if (element.Section != section)
            {
                throw Invalid(path, $"la référence « {idText} » est dans la mauvaise section", source, "REFERENCE_SECTION_MISMATCH");
            }

            if (!referencedIds.Add(id))
            {
                throw Invalid(path, $"l’élément « {idText} » est référencé plusieurs fois", source, "REFERENCE_DUPLICATE");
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
            throw Invalid(path, "les consignes ne peuvent pas insérer d’éléments", source, "INSTRUCTIONS_REFERENCE_FORBIDDEN");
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
            throw Invalid(path, exception.Message, source, "MARKDOWN_REFERENCE_MALFORMED");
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
            throw Invalid(path, "l’image doit être un chemin relatif local", source, "IMAGE_PATH_INVALID");
        }

        var segments = assetName.Replace('\\', '/').Split('/');
        if (segments.Any(segment => segment is "" or "." or ".."))
        {
            throw Invalid(path, "le chemin d’image doit rester dans le dossier autorisé", source,
                segments.Contains("..") ? "IMAGE_PATH_OUTSIDE_ROOT" : "IMAGE_PATH_INVALID");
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
                throw Invalid(path, "le fichier image est introuvable", source, "IMAGE_NOT_FOUND");
            }

            if ((fileSystemInfo.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw Invalid(path, "les liens symboliques dans le chemin d’image sont interdits", source, "IMAGE_LINK_FORBIDDEN");
            }
        }

        var file = new FileInfo(current);
        if (!string.Equals(file.Extension, ".png", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(file.Extension, ".jpg", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(file.Extension, ".jpeg", StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid(path, "seuls les formats PNG et JPEG sont pris en charge", source, "IMAGE_FORMAT_UNSUPPORTED");
        }

        if (file.Length is < 1 or > MaximumImageBytes)
        {
            throw Invalid(path, "une image est limitée à 4 Mio", source, "IMAGE_SIZE_INVALID");
        }

        var data = LocalFilePaths.ReadAllBytes(file.FullName, MaximumImageBytes, "IMAGE_SIZE_INVALID");
        var validationError = CardImageValidator.GetValidationDiagnostic(data);
        if (validationError is not null)
        {
            throw Invalid(path, validationError.Message, source, validationError.Code);
        }

        return data;
    }

    private static string GetImageRoot(string path)
    {
        var root = Path.GetFullPath(path);
        var directory = new DirectoryInfo(root);
        if (!directory.Exists)
        {
            throw new DeckSourceException("$.elements", null, "le dossier d’images est introuvable", "IMAGE_DIRECTORY_NOT_FOUND");
        }

        LocalFilePaths.RejectLinks(root);

        return root;
    }

    private static string ReadUid(YamlMappingNode mapping, string path)
    {
        var uidPath = $"{path}.uid";
        if (!TryGet(mapping, "uid", out var node))
        {
            return Guid.NewGuid().ToString("D").ToUpperInvariant();
        }

        return NormalizeId(ReadRequiredString(node, uidPath), uidPath, node, "UID_INVALID");
    }

    private static string NormalizeId(string value, string path, YamlNode source, string code = "IDENTIFIER_INVALID")
    {
        if (!DeckIdentifier.IsValid(value))
        {
            throw Invalid(path, "l’identifiant doit commencer et finir par une lettre ASCII ou un chiffre", source, code);
        }

        return value.ToUpperInvariant();
    }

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
                throw Invalid($"{path}.{key}", "propriété inconnue", keyNode, "YAML_FIELD_UNKNOWN");
            }
        }
    }

    private static YamlNode Required(YamlMappingNode mapping, string property, string path, string code = "YAML_FIELD_MISSING") =>
        TryGet(mapping, property, out var value)
            ? value
            : throw Invalid($"{path}.{property}", "champ obligatoire absent", mapping,
                path == "$" && property == "title" ? "DECK_TITLE_INVALID" : code);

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

    private static YamlSequenceNode RequireSequence(YamlNode node, string path, string code = "YAML_STRUCTURE_INVALID") =>
        node as YamlSequenceNode
        ?? throw Invalid(path, "une liste YAML est attendue", node, code);

    private static string ReadRequiredString(YamlNode node, string path)
    {
        if (node is not YamlScalarNode scalar || IsNull(scalar))
        {
            throw Invalid(path, "une chaîne est attendue", node, "YAML_VALUE_TYPE_INVALID");
        }

        if (IsNonStringScalar(scalar))
        {
            throw Invalid(path, "une chaîne est attendue (utiliser des guillemets pour un nombre ou booléen)", node, "YAML_VALUE_TYPE_INVALID");
        }

        return scalar.Value ?? string.Empty;
    }

    private static string ReadNonEmptyString(YamlNode node, string path, string code = "YAML_VALUE_EMPTY")
    {
        var value = ReadRequiredString(node, path);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw Invalid(path, "la chaîne ne peut pas être vide ou blanche", node, code);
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
            throw Invalid($"{path}.{property}", "une chaîne est attendue", node, "YAML_VALUE_TYPE_INVALID");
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

        throw Invalid($"{path}.{property}", "une valeur booléenne true ou false est attendue", node, "YAML_VALUE_TYPE_INVALID");
    }

    private static string? OptionalId(YamlMappingNode mapping, string property, string path)
    {
        if (!TryGet(mapping, property, out var node))
        {
            return null;
        }

        return NormalizeId(ReadRequiredString(node, $"{path}.{property}"), $"{path}.{property}", node, "EXPECTED_OPTION_UNKNOWN");
    }

    private static int ReadInteger(YamlNode node, string path)
    {
        if (node is YamlScalarNode { Style: ScalarStyle.Plain, Value: { } text }
            && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        throw Invalid(path, "un entier YAML est attendu", node, "YAML_VALUE_TYPE_INVALID");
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
            var line = checked((int)current.Start.Line);
            if (current is AnchorAlias || current is NodeEvent { Anchor.IsEmpty: false })
            {
                throw new DeckSourceException("$", line, "les ancres et alias YAML ne sont pas pris en charge",
                    "YAML_ALIAS_UNSUPPORTED", checked((int)current.Start.Column));
            }

            if (current is NodeEvent node && !node.Tag.IsEmpty)
            {
                throw new DeckSourceException("$", line, "les tags YAML explicites ne sont pas pris en charge",
                    "YAML_TAG_UNSUPPORTED", checked((int)current.Start.Column));
            }

            if (current is MappingStart or SequenceStart && ++depth > 64)
            {
                throw new DeckSourceException("$", line, "la profondeur YAML dépasse 64",
                    "YAML_DEPTH_EXCEEDED", checked((int)current.Start.Column));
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
            throw Invalid(path, $"un champ ne peut pas dépasser {MaximumFieldCharacters} caractères", source, "FIELD_TOO_LONG");
        }
    }

    private static int CountCharacters(string value) => value.EnumerateRunes().Count();

    private static DeckSourceException Invalid(string path, string detail, YamlNode source, string code = "YAML_STRUCTURE_INVALID") =>
        new(path, checked((int)source.Start.Line), detail, code, checked((int)source.Start.Column));

    private static void AddSourceContext(DeckSourceException exception, YamlNode root)
    {
        var node = root;
        DeckDiagnosticCard? card = null;
        foreach (Match part in Regex.Matches(exception.Path, @"\.([^.\[]+)|\[(\d+)\]", RegexOptions.CultureInvariant))
        {
            if (part.Groups[1].Success && node is YamlMappingNode mapping
                && TryGet(mapping, part.Groups[1].Value, out var value))
            {
                node = value;
            }
            else if (part.Groups[2].Success && node is YamlSequenceNode sequence
                && int.TryParse(part.Groups[2].Value, out var index) && index < sequence.Children.Count)
            {
                node = sequence.Children[index];
                if (card is null && exception.Path.StartsWith("$.cards[", StringComparison.Ordinal))
                {
                    var uid = node is YamlMappingNode cardNode && TryGet(cardNode, "uid", out var uidNode)
                        && uidNode is YamlScalarNode scalar && DeckIdentifier.IsValid(scalar.Value)
                            ? scalar.Value.ToUpperInvariant() : null;
                    card = new DeckDiagnosticCard(index, uid);
                }
            }
            else
            {
                break;
            }
        }

        DeckDiagnostics.Attach(exception, DeckDiagnostics.Get(exception)! with
        {
            Line = checked((int)node.Start.Line),
            Column = checked((int)node.Start.Column),
            Card = card
        });
    }

    private static void RejectAliasesAndTags(YamlNode root)
    {
        var seen = new HashSet<YamlNode>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<YamlNode>();
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            if (!seen.Add(node))
            {
                throw Invalid("$", "les alias YAML ne sont pas pris en charge", node, "YAML_ALIAS_UNSUPPORTED");
            }

            if (!node.Tag.IsEmpty)
            {
                throw Invalid("$", "les tags YAML explicites ne sont pas pris en charge", node, "YAML_TAG_UNSUPPORTED");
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
