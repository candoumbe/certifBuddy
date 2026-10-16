using System.Text.Json;
using CertifBuddy.Domain.UserCollections;

namespace CertifBuddy.Application.UserCollections;

public sealed class DeckJsonV1Parser(TimeProvider timeProvider)
{
    private const int MaximumCards = 2_000;
    private const int MaximumErrors = 100;

    public DeckImportResult Parse(JsonElement root, string ownerId)
    {
        var errors = new List<DeckImportError>();
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Invalid("$", "invalid_type", "The JSON root must be an object.");
        }

        ValidateObjectProperties(root, ["format", "schemaVersion", "title", "cards"], "$", errors);

        var format = ReadRequiredString(root, "format", "$", errors);
        if (format is not null && format != "certif-buddy")
        {
            AddError(errors, "$.format", "unsupported_format", "format must be 'certif-buddy'.");
        }

        if (!root.TryGetProperty("schemaVersion", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out var schemaVersion))
        {
            AddError(errors, "$.schemaVersion", "invalid_schema_version", "schemaVersion must be the integer 1.");
        }
        else if (schemaVersion != 1)
        {
            AddError(errors, "$.schemaVersion", "unsupported_schema_version", "Only schemaVersion 1 is supported.");
        }

        var title = ReadRequiredString(root, "title", "$", errors);
        if (title?.Length > 200)
        {
            AddError(errors, "$.title", "value_too_long", "title must be at most 200 characters.");
        }

        var cards = new List<DeckCard>();
        if (!root.TryGetProperty("cards", out var cardsElement) || cardsElement.ValueKind != JsonValueKind.Array)
        {
            AddError(errors, "$.cards", "invalid_cards", "cards must be an array.");
        }
        else if (cardsElement.GetArrayLength() is 0 or > MaximumCards)
        {
            AddError(errors, "$.cards", "invalid_card_count", "cards must contain between 1 and 2000 cards.");
        }
        else
        {
            var index = 0;
            foreach (var cardElement in cardsElement.EnumerateArray())
            {
                var card = ParseCard(cardElement, index, errors);
                if (card is not null)
                {
                    cards.Add(card);
                }

                if (errors.Count >= MaximumErrors)
                {
                    break;
                }

                index++;
            }
        }

        if (errors.Count > 0)
        {
            return new DeckImportResult(null, errors);
        }

        var now = timeProvider.GetUtcNow();
        return new DeckImportResult(
            PersonalDeck.CreateDraft(ownerId, title!, cards, now),
            []);
    }

    private static DeckCard? ParseCard(
        JsonElement element,
        int index,
        List<DeckImportError> errors)
    {
        var path = $"$.cards[{index}]";
        if (element.ValueKind != JsonValueKind.Object)
        {
            AddError(errors, path, "invalid_type", "Each card must be an object.");
            return null;
        }

        ValidateObjectProperties(
            element,
            ["type", "front", "back", "choices", "correctChoiceIds", "explanation", "language", "tags", "provenance"],
            path,
            errors);

        var cardType = ReadRequiredString(element, "type", path, errors);
        if (cardType is not ("basic" or "mcq"))
        {
            AddError(errors, $"{path}.type", "unsupported_card_type", "type must be 'basic' or 'mcq'.");
        }

        var front = ReadRequiredString(element, "front", path, errors);
        var back = ReadNullableString(element, "back", path, errors, required: true);
        var explanation = ReadNullableString(
            element,
            "explanation",
            path,
            errors,
            required: true,
            requireNonEmpty: false);
        var language = ReadRequiredString(element, "language", path, errors);
        if (language is not ("fr" or "en"))
        {
            AddError(errors, $"{path}.language", "invalid_language", "language must be 'fr' or 'en'.");
        }

        var choices = ParseChoices(element, path, errors);
        var correctChoiceIds = ParseStringArray(element, "correctChoiceIds", path, errors, required: true);
        var tags = ParseStringArray(element, "tags", path, errors, required: true);
        var provenance = ParseProvenance(element, path, errors);

        if (cardType == "basic")
        {
            if (string.IsNullOrWhiteSpace(back))
            {
                AddError(errors, $"{path}.back", "required_value", "Basic cards require a non-empty back.");
            }

            if (choices.Count != 0 || correctChoiceIds.Count != 0)
            {
                AddError(errors, path, "invalid_basic_card", "Basic cards cannot contain choices or correctChoiceIds.");
            }
        }
        else if (cardType == "mcq")
        {
            if (back is not null)
            {
                AddError(errors, $"{path}.back", "invalid_mcq_back", "MCQ cards must set back to null.");
            }

            if (choices.Count < 2)
            {
                AddError(errors, $"{path}.choices", "too_few_choices", "MCQ cards require at least two choices.");
            }

            if (correctChoiceIds.Count == 0)
            {
                AddError(errors, $"{path}.correctChoiceIds", "missing_correct_choice", "MCQ cards require at least one correct choice.");
            }
            else if (correctChoiceIds.Distinct(StringComparer.Ordinal).Count() != correctChoiceIds.Count
                || correctChoiceIds.Any(id => choices.All(choice => choice.Id != id)))
            {
                AddError(errors, $"{path}.correctChoiceIds", "invalid_correct_choice", "Correct choice IDs must be unique IDs from choices.");
            }
        }

        if (front is null || language is null || cardType is not ("basic" or "mcq"))
        {
            return null;
        }

        return new DeckCard(
            Guid.NewGuid(),
            cardType,
            front,
            back,
            choices,
            correctChoiceIds,
            explanation,
            language,
            tags,
            provenance,
            true,
            false);
    }

    private static List<DeckChoice> ParseChoices(
        JsonElement card,
        string path,
        List<DeckImportError> errors)
    {
        var choices = new List<DeckChoice>();
        if (!card.TryGetProperty("choices", out var element) || element.ValueKind != JsonValueKind.Array)
        {
            AddError(errors, $"{path}.choices", "invalid_choices", "choices must be an array.");
            return choices;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var choice in element.EnumerateArray())
        {
            var choicePath = $"{path}.choices[{index++}]";
            if (choice.ValueKind != JsonValueKind.Object)
            {
                AddError(errors, choicePath, "invalid_type", "Each choice must be an object.");
                continue;
            }

            ValidateObjectProperties(choice, ["id", "text"], choicePath, errors);
            var id = ReadRequiredString(choice, "id", choicePath, errors);
            var text = ReadRequiredString(choice, "text", choicePath, errors);
            if (id is not null && !ids.Add(id))
            {
                AddError(errors, $"{choicePath}.id", "duplicate_choice_id", "Choice IDs must be unique within a card.");
            }

            if (id is not null && text is not null)
            {
                choices.Add(new DeckChoice(id, text));
            }
        }

        return choices;
    }

    private static List<string> ParseStringArray(
        JsonElement parent,
        string propertyName,
        string path,
        List<DeckImportError> errors,
        bool required)
    {
        var values = new List<string>();
        if (!parent.TryGetProperty(propertyName, out var element))
        {
            if (required)
            {
                AddError(errors, $"{path}.{propertyName}", "required_property", $"{propertyName} is required.");
            }

            return values;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            AddError(errors, $"{path}.{propertyName}", "invalid_type", $"{propertyName} must be an array.");
            return values;
        }

        var index = 0;
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                AddError(errors, $"{path}.{propertyName}[{index}]", "invalid_type", "Array values must be strings.");
            }
            else
            {
                var value = item.GetString()!;
                if (propertyName == "tags" && string.IsNullOrWhiteSpace(value))
                {
                    AddError(errors, $"{path}.{propertyName}[{index}]", "required_value", "Tags cannot be empty.");
                }
                else
                {
                    values.Add(value);
                }
            }

            index++;
        }

        if (propertyName == "correctChoiceIds"
            && values.Distinct(StringComparer.Ordinal).Count() != values.Count)
        {
            AddError(errors, $"{path}.{propertyName}", "duplicate_correct_choice", "Correct choice IDs must not be repeated.");
        }

        return values;
    }

    private static DeckCardProvenance? ParseProvenance(
        JsonElement card,
        string path,
        List<DeckImportError> errors)
    {
        if (!card.TryGetProperty("provenance", out var element))
        {
            AddError(errors, $"{path}.provenance", "required_property", "provenance is required.");
            return null;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var provenancePath = $"{path}.provenance";
        if (element.ValueKind != JsonValueKind.Object)
        {
            AddError(errors, provenancePath, "invalid_type", "provenance must be an object or null.");
            return null;
        }

        ValidateObjectProperties(
            element,
            ["sourceName", "locator", "excerpt", "answerOrigin"],
            provenancePath,
            errors);

        var sourceName = ReadNullableString(element, "sourceName", provenancePath, errors, required: true);
        var locator = ReadNullableString(element, "locator", provenancePath, errors, required: true);
        var excerpt = ReadNullableString(element, "excerpt", provenancePath, errors, required: true);
        var answerOrigin = ReadNullableString(element, "answerOrigin", provenancePath, errors, required: true);
        if (answerOrigin is not null and not ("source" or "user_completed"))
        {
            AddError(
                errors,
                $"{provenancePath}.answerOrigin",
                "invalid_answer_origin",
                "answerOrigin must be 'source', 'user_completed', or null.");
        }

        return new DeckCardProvenance(sourceName, locator, excerpt, answerOrigin);
    }

    private static string? ReadRequiredString(
        JsonElement parent,
        string propertyName,
        string path,
        List<DeckImportError> errors)
    {
        if (!parent.TryGetProperty(propertyName, out var element))
        {
            AddError(errors, $"{path}.{propertyName}", "required_property", $"{propertyName} is required.");
            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            AddError(errors, $"{path}.{propertyName}", "invalid_type", $"{propertyName} must be a string.");
            return null;
        }

        var value = element.GetString();
        if (string.IsNullOrWhiteSpace(value))
        {
            AddError(errors, $"{path}.{propertyName}", "required_value", $"{propertyName} cannot be empty.");
            return null;
        }

        return value;
    }

    private static string? ReadNullableString(
        JsonElement parent,
        string propertyName,
        string path,
        List<DeckImportError> errors,
        bool required,
        bool requireNonEmpty = true)
    {
        if (!parent.TryGetProperty(propertyName, out var element))
        {
            if (required)
            {
                AddError(errors, $"{path}.{propertyName}", "required_property", $"{propertyName} is required.");
            }

            return null;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            AddError(errors, $"{path}.{propertyName}", "invalid_type", $"{propertyName} must be a string or null.");
            return null;
        }

        var value = element.GetString();
        if (required && requireNonEmpty && string.IsNullOrWhiteSpace(value))
        {
            AddError(errors, $"{path}.{propertyName}", "required_value", $"{propertyName} cannot be empty.");
        }

        return value;
    }

    private static void ValidateObjectProperties(
        JsonElement element,
        IReadOnlyCollection<string> allowedProperties,
        string path,
        List<DeckImportError> errors)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                AddError(errors, $"{path}.{property.Name}", "duplicate_property", "JSON properties must not be repeated.");
            }
            else if (!allowedProperties.Contains(property.Name, StringComparer.Ordinal))
            {
                AddError(errors, $"{path}.{property.Name}", "unknown_property", "This property is not supported.");
            }
        }
    }

    private static void AddError(
        List<DeckImportError> errors,
        string path,
        string code,
        string message)
    {
        if (errors.Count < MaximumErrors)
        {
            errors.Add(new DeckImportError(path, code, message));
        }
    }

    private static DeckImportResult Invalid(string path, string code, string message) =>
        new(null, [new DeckImportError(path, code, message)]);
}
