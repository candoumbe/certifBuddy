using System.Text;
using System.Text.Json;
using CertifBuddy.Core;

namespace CertifBuddy.Decks;

public sealed class PackageImportParser
{
    public const int MaximumFileSizeBytes = 50 * 1024 * 1024;
    public const int MaximumCards = 5000;
    private const int MaximumTagsPerCard = CardContentValidator.MaximumTagsPerCard;
    private const int MaximumJsonDepth = 64;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private static readonly HashSet<string> PackageProperties =
        new(StringComparer.Ordinal)
        {
            "format",
            "schemaVersion",
            "title",
            "cards"
        };

    private static readonly HashSet<string> CardProperties =
        new(StringComparer.Ordinal)
        {
            "type",
            "question",
            "image",
            "answer",
            "answerImage",
            "explanation",
            "language",
            "tags",
            "choices"
        };

    private static readonly HashSet<string> ChoiceProperties =
        new(StringComparer.Ordinal)
        {
            "text",
            "correct"
        };

    public ImportedPackage Parse(ReadOnlySpan<byte> utf8Json, string uiLanguage = "fr")
    {
        if (uiLanguage is not ("fr" or "en"))
        {
            throw new ArgumentOutOfRangeException(nameof(uiLanguage));
        }

        if (utf8Json.Length > MaximumFileSizeBytes)
        {
            throw DeckDiagnostics.Attach(new PackageImportException(
                UiText.Format(
                    "ParserFileTooLarge",
                    uiLanguage,
                    MaximumFileSizeBytes / 1024 / 1024)),
                new DeckDiagnostic("error", "LEGACY_JSON_TOO_LARGE", "Le fichier JSON legacy dépasse 50 Mio.", "$"));
        }

        string json;
        try
        {
            json = StrictUtf8.GetString(utf8Json);
        }
        catch (DecoderFallbackException exception)
        {
            throw new PackageImportException(
                UiText.Get("ParserInvalidUtf8", uiLanguage),
                exception);
        }

        if (json.Length > 0 && json[0] == '\uFEFF')
        {
            json = json[1..];
        }

        try
        {
            using var document = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                    MaxDepth = MaximumJsonDepth
                });

            ValidateNoDuplicateProperties(document.RootElement, "$");
            try
            {
                return ReadPackage(document.RootElement);
            }
            catch (PackageImportException exception)
            {
                throw new PackageImportException(
                    UiText.TranslateImportError(exception.Message, uiLanguage),
                    exception);
            }
        }
        catch (JsonException exception)
        {
            var line = (exception.LineNumber ?? 0) + 1;
            var column = (exception.BytePositionInLine ?? 0) + 1;
            throw DeckDiagnostics.Attach(new PackageImportException(
                UiText.Format("ParserMalformedJson", uiLanguage, line, column),
                exception), new DeckDiagnostic("error", "LEGACY_JSON_INVALID",
                    UiText.Format("ParserMalformedJson", uiLanguage, line, column), "$", checked((int)line), checked((int)column)));
        }
    }

    private static ImportedPackage ReadPackage(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw Invalid("$", "la racine JSON doit être un objet");
        }

        ValidateKnownProperties(root, PackageProperties, "$");

        var format = ReadRequiredString(root, "format", "$");
        if (!string.Equals(format, "certif-buddy", StringComparison.Ordinal))
        {
            throw Invalid("$.format", "la valeur attendue est « certif-buddy »");
        }

        if (!root.TryGetProperty("schemaVersion", out var versionElement))
        {
            throw Invalid("$.schemaVersion", "champ obligatoire absent");
        }

        if (versionElement.ValueKind != JsonValueKind.Number
            || !versionElement.TryGetInt32(out var version))
        {
            throw Invalid("$.schemaVersion", "un entier est attendu");
        }

        if (version != 1)
        {
            throw Invalid("$.schemaVersion", $"la version {version} n’est pas prise en charge");
        }

        var title = ReadRequiredString(root, "title", "$").Trim();
        var titleLength = CountCharacters(title);
        if (titleLength is < 1 or > 100)
        {
            throw Invalid("$.title", "le titre doit contenir entre 1 et 100 caractères après trim");
        }

        if (!root.TryGetProperty("cards", out var cardsElement))
        {
            throw Invalid("$.cards", "champ obligatoire absent");
        }

        if (cardsElement.ValueKind != JsonValueKind.Array)
        {
            throw Invalid("$.cards", "un tableau est attendu");
        }

        var cardCount = cardsElement.GetArrayLength();
        if (cardCount is < 1 or > MaximumCards)
        {
            throw Invalid(
                "$.cards",
                $"le paquet doit contenir entre 1 et {MaximumCards} cartes");
        }

        var cards = new List<ImportedCard>(cardCount);
        var position = 0;
        foreach (var cardElement in cardsElement.EnumerateArray())
        {
            cards.Add(ReadCard(cardElement, position));
            position++;
        }

        return new ImportedPackage(title, cards);
    }

    private static ImportedCard ReadCard(JsonElement element, int position)
    {
        var path = $"$.cards[{position}]";
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Invalid(path, "une carte doit être un objet");
        }

        ValidateKnownProperties(element, CardProperties, path);
        var type = ReadCardType(element, path);
        var imageData = ReadImageData(element, path);
        var answerImageData = ReadImageData(element, path, "answerImage");
        string question;
        if (!element.TryGetProperty("question", out var questionElement))
        {
            if (imageData is null)
            {
                throw Invalid($"{path}.question", "champ obligatoire absent");
            }

            question = string.Empty;
        }
        else if (questionElement.ValueKind != JsonValueKind.String)
        {
            throw Invalid($"{path}.question", "une chaîne est attendue");
        }
        else
        {
            question = questionElement.GetString() ?? string.Empty;
        }

        var choices = ReadChoices(element, type, path);
        var answer = type == CardType.Qcm
            ? ReadOptionalString(element, "answer", path)
            : ReadRequiredString(element, "answer", path);
        if (type == CardType.Qcm && string.IsNullOrWhiteSpace(answer))
        {
            answer = CardChoices.DeriveAnswer(choices);
        }

        string? explanation = null;
        if (element.TryGetProperty("explanation", out var explanationElement)
            && explanationElement.ValueKind != JsonValueKind.Null)
        {
            if (explanationElement.ValueKind != JsonValueKind.String)
            {
                throw Invalid($"{path}.explanation", "une chaîne ou null est attendu");
            }

            explanation = explanationElement.GetString();
        }

        string? language = null;
        if (element.TryGetProperty("language", out var languageElement))
        {
            if (languageElement.ValueKind != JsonValueKind.String)
            {
                throw Invalid($"{path}.language", "une balise de langue BCP 47 est attendue");
            }

            language = languageElement.GetString();
            if (language is null
                || CountCharacters(language) is < 2 or > 255
                || !LanguageTagValidator.IsValid(language))
            {
                throw Invalid($"{path}.language", "la balise de langue BCP 47 est invalide");
            }
        }

        var tags = ReadTags(element, path);
        return new ImportedCard(question, answer!, explanation, language, tags)
        {
            Type = type,
            Choices = choices,
            ImageData = imageData,
            AnswerImageData = answerImageData
        };
    }

    private static CardType ReadCardType(JsonElement card, string path)
    {
        if (!card.TryGetProperty("type", out var typeElement))
        {
            return CardType.Card;
        }

        if (typeElement.ValueKind != JsonValueKind.String
            || !CardChoices.TryParseType(typeElement.GetString(), out var type))
        {
            throw Invalid($"{path}.type", UiText.Get("ParserCardType"));
        }

        return type;
    }

    private static IReadOnlyList<CardChoice> ReadChoices(
        JsonElement card,
        CardType type,
        string path)
    {
        var choicesPath = $"{path}.choices";
        if (!card.TryGetProperty("choices", out var choicesElement))
        {
            if (type == CardType.Qcm)
            {
                throw Invalid(choicesPath, "champ obligatoire absent");
            }

            return Array.Empty<CardChoice>();
        }

        if (type == CardType.Card)
        {
            throw Invalid(choicesPath, UiText.Get("ParserChoicesOnlyForQcm"));
        }

        if (choicesElement.ValueKind != JsonValueKind.Array)
        {
            throw Invalid(choicesPath, "un tableau est attendu");
        }

        var choices = new List<CardChoice>(choicesElement.GetArrayLength());
        var position = 0;
        foreach (var choiceElement in choicesElement.EnumerateArray())
        {
            var choicePath = $"{choicesPath}[{position}]";
            if (choiceElement.ValueKind != JsonValueKind.Object)
            {
                throw Invalid(choicePath, UiText.Get("ParserChoiceObject"));
            }

            ValidateKnownProperties(choiceElement, ChoiceProperties, choicePath);
            var text = ReadRequiredString(choiceElement, "text", choicePath);
            var isCorrect = false;
            if (choiceElement.TryGetProperty("correct", out var correctElement))
            {
                if (correctElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    throw Invalid($"{choicePath}.correct", UiText.Get("ParserExpectedBoolean"));
                }

                isCorrect = correctElement.GetBoolean();
            }

            choices.Add(new CardChoice(text, isCorrect));
            position++;
        }

        var error = CardChoices.GetValidationError(type, choices);
        if (error is not null)
        {
            throw Invalid(choicesPath, error);
        }

        return CardChoices.Normalize(choices);
    }

    private static string? ReadOptionalString(
        JsonElement element,
        string propertyName,
        string parentPath)
    {
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            throw Invalid($"{parentPath}.{propertyName}", "une chaîne ou null est attendu");
        }

        return property.GetString();
    }

    private static byte[]? ReadImageData(
        JsonElement card,
        string path,
        string propertyName = "image")
    {
        if (!card.TryGetProperty(propertyName, out var imageElement)
            || imageElement.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var imagePath = $"{path}.{propertyName}";
        if (imageElement.ValueKind != JsonValueKind.String)
        {
            throw Invalid(imagePath, "une chaîne base64 ou null est attendue");
        }

        var encoded = imageElement.GetString()
            ?? throw Invalid(imagePath, "une chaîne base64 est attendue");
        var maximumEncodedLength =
            ((CardImageValidator.MaximumImageSizeBytes + 2) / 3) * 4;
        if (encoded.Length > maximumEncodedLength)
        {
            throw Invalid(imagePath, UiText.Get("ParserImageSize"), "IMAGE_SIZE_INVALID");
        }

        byte[] imageData;
        try
        {
            imageData = Convert.FromBase64String(encoded);
        }
        catch (FormatException)
        {
            throw Invalid(imagePath, "une chaîne base64 valide est attendue");
        }

        var validationError = CardImageValidator.GetValidationDiagnostic(imageData);
        if (validationError is not null)
        {
            throw Invalid(imagePath, validationError.Message, validationError.Code);
        }

        return imageData;
    }

    private static IReadOnlyList<string> ReadTags(JsonElement card, string path)
    {
        if (!card.TryGetProperty("tags", out var tagsElement))
        {
            return Array.Empty<string>();
        }

        if (tagsElement.ValueKind != JsonValueKind.Array)
        {
            throw Invalid($"{path}.tags", "un tableau de chaînes est attendu");
        }

        if (tagsElement.GetArrayLength() > MaximumTagsPerCard)
        {
            throw Invalid($"{path}.tags", $"au plus {MaximumTagsPerCard} tags sont autorisés");
        }

        var tags = new List<string>();
        var uniqueTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var position = 0;
        foreach (var tagElement in tagsElement.EnumerateArray())
        {
            var tagPath = $"{path}.tags[{position}]";
            if (tagElement.ValueKind != JsonValueKind.String)
            {
                throw Invalid(tagPath, "un tag doit être une chaîne");
            }

            var tag = (tagElement.GetString()
                ?? throw Invalid(tagPath, "un tag doit être une chaîne")).Trim();
            var tagLength = CountCharacters(tag);
            if (tagLength is < 1 or > 64)
            {
                throw Invalid(tagPath, "un tag doit contenir entre 1 et 64 caractères après trim");
            }

            if (uniqueTags.Add(tag))
            {
                tags.Add(tag);
            }

            position++;
        }

        return tags;
    }

    private static string ReadRequiredString(
        JsonElement element,
        string propertyName,
        string parentPath)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            throw Invalid($"{parentPath}.{propertyName}", "champ obligatoire absent");
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            throw Invalid($"{parentPath}.{propertyName}", "une chaîne est attendue");
        }

        return property.GetString()
            ?? throw Invalid($"{parentPath}.{propertyName}", "une chaîne est attendue");
    }

    private static void ValidateKnownProperties(
        JsonElement element,
        HashSet<string> allowedProperties,
        string path)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!allowedProperties.Contains(property.Name))
            {
                throw Invalid($"{path}.{property.Name}", "propriété inconnue");
            }
        }
    }

    private static void ValidateNoDuplicateProperties(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var propertyNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                var propertyPath = $"{path}.{property.Name}";
                if (!propertyNames.Add(property.Name))
                {
                    throw Invalid(propertyPath, "propriété JSON dupliquée");
                }

                ValidateNoDuplicateProperties(property.Value, propertyPath);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            var position = 0;
            foreach (var item in element.EnumerateArray())
            {
                ValidateNoDuplicateProperties(item, $"{path}[{position}]");
                position++;
            }
        }
    }

    private static int CountCharacters(string value)
    {
        var count = 0;
        foreach (var _ in value.EnumerateRunes())
        {
            count++;
        }

        return count;
    }

    private static PackageImportException Invalid(string path, string detail, string code = "LEGACY_JSON_INVALID")
    {
        return DeckDiagnostics.Attach(new PackageImportException($"{path} : {detail}."),
            new DeckDiagnostic("error", code, detail, path));
    }
}
