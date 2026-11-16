using System.Text;

namespace CertifBuddy.Core;

public static class DeckV2Validator
{
    public static void Validate(DeckV2 deck, bool validateBusiness = true)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ValidateUid(deck.Uid, "$.uid");
        if (string.IsNullOrWhiteSpace(deck.Title))
        {
            throw Invalid("$.title", "le titre ne peut pas être vide");
        }

        if (deck.Language is { } language
            && (CountCharacters(language) is < 2 or > 255
                || !PackageImportParser.IsValidLanguageTag(language)))
        {
            throw Invalid("$.language", "la balise BCP 47 est invalide");
        }

        if (deck.Cards is null || deck.Cards.Count is < 1 or > DeckV2Parser.MaximumCards)
        {
            throw Invalid("$.cards", $"le deck doit contenir de 1 à {DeckV2Parser.MaximumCards} cartes");
        }

        var cardUids = new HashSet<string>(StringComparer.Ordinal);
        var totalImageBytes = 0L;
        for (var index = 0; index < deck.Cards.Count; index++)
        {
            var card = deck.Cards[index]
                ?? throw Invalid($"$.cards[{index}]", "la carte ne peut pas être nulle");
            ValidateCard(card, index, ref totalImageBytes, validateBusiness);
            if (!cardUids.Add(card.Uid))
            {
                throw Invalid($"$.cards[{index}].uid", "UID de carte dupliqué dans le deck");
            }
        }
    }

    private static void ValidateCard(DeckCardV2 card, int index, ref long totalImageBytes, bool validateBusiness)
    {
        var path = $"$.cards[{index}]";
        ValidateUid(card.Uid, $"{path}.uid");
        ValidateFieldLength(card.Instructions, $"{path}.instructions");
        ValidateFieldLength(card.Question, $"{path}.question");
        ValidateFieldLength(card.Answer, $"{path}.answer");
        if (card.Elements is null || card.Elements.Count > DeckV2Parser.MaximumElementsPerCard)
        {
            throw Invalid($"{path}.elements", "la liste d’éléments est invalide");
        }

        if (card.Tags is null || card.Tags.Count > CardContentValidator.MaximumTagsPerCard)
        {
            throw Invalid($"{path}.tags", "la liste de tags est invalide");
        }

        foreach (var tag in card.Tags)
        {
            if (string.IsNullOrWhiteSpace(tag) || CountCharacters(tag) > 64)
            {
                throw Invalid($"{path}.tags", "un tag doit contenir de 1 à 64 caractères");
            }
        }

        var elements = new Dictionary<string, DeckElementV2>(StringComparer.Ordinal);
        for (var elementIndex = 0; elementIndex < card.Elements.Count; elementIndex++)
        {
            var element = card.Elements[elementIndex]
                ?? throw Invalid($"{path}.elements[{elementIndex}]", "l’élément ne peut pas être nul");
            var elementPath = $"{path}.elements[{elementIndex}]";
            ValidateId(element.Id, $"{elementPath}.id");
            if (!elements.TryAdd(element.Id, element))
            {
                throw Invalid($"{elementPath}.id", "identifiant d’élément dupliqué");
            }

            if (!Enum.IsDefined(element.Kind) || !Enum.IsDefined(element.Section))
            {
                throw Invalid(elementPath, "type ou section d’élément inconnu");
            }

            switch (element)
            {
                case DeckImageV2 image:
                    if (image.Kind != DeckElementKind.Image
                        || string.IsNullOrWhiteSpace(image.AssetName)
                        || image.ImageData is null
                        || CardImageValidator.GetValidationError(image.ImageData) is not null)
                    {
                        throw Invalid(elementPath, "image absente ou invalide");
                    }

                    totalImageBytes += image.ImageData.Length;
                    if (totalImageBytes > DeckV2Parser.MaximumTotalImageBytes)
                    {
                        throw Invalid($"{path}.elements", "les images cumulées dépassent 50 Mio");
                    }

                    break;
                case DeckCheckboxV2 checkbox:
                    if (checkbox.Kind != DeckElementKind.Checkbox
                        || checkbox.Section != DeckSection.Question
                        || string.IsNullOrWhiteSpace(checkbox.Label))
                    {
                        throw Invalid(elementPath, "la case à cocher est invalide");
                    }

                    break;
                case DeckChoiceControlV2 control:
                    ValidateControl(control, elementPath);
                    break;
                default:
                    throw Invalid(elementPath, "type d’élément inconnu");
            }
        }

        var referencedIds = new HashSet<string>(StringComparer.Ordinal);
        var question = NormalizeAndValidateReferences(
            card.Question,
            $"{path}.question",
            DeckSection.Question,
            elements,
            referencedIds);
        var answer = NormalizeAndValidateReferences(
            card.Answer,
            $"{path}.answer",
            DeckSection.Answer,
            elements,
            referencedIds);
        ValidateInstructions(card.Instructions, $"{path}.instructions");

        if (validateBusiness && !HasVisibleText(question)
            && !card.Elements.Any(element => element.Section == DeckSection.Question))
        {
            throw Invalid($"{path}.question", "la question composée est vide");
        }

        var hasExplicitAnswer = HasVisibleText(answer)
            || card.Elements.Any(element => element is DeckImageV2 { Section: DeckSection.Answer });
        var controls = card.Elements
            .Where(element => element is DeckCheckboxV2 or DeckChoiceControlV2)
            .ToArray();
        if (validateBusiness && !hasExplicitAnswer
            && (controls.Length == 0 || controls.Any(element => element switch
            {
                DeckCheckboxV2 checkbox => checkbox.Expected is null,
                DeckChoiceControlV2 control => control.Expected is null,
                _ => false
            })))
        {
            throw Invalid($"{path}.answer", "la réponse composée est vide et ne peut pas être générée");
        }
    }

    private static void ValidateControl(DeckChoiceControlV2 control, string path)
    {
        if (control.Section != DeckSection.Question
            || control.Kind is not (DeckElementKind.Radio or DeckElementKind.Select)
            || control.Options is null
            || control.Options.Count is < 2 or > DeckV2Parser.MaximumOptionsPerControl)
        {
            throw Invalid(path, "le contrôle de choix est invalide");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var option in control.Options)
        {
            if (option is null || string.IsNullOrWhiteSpace(option.Label))
            {
                throw Invalid($"{path}.options", "chaque option doit avoir un libellé");
            }

            ValidateId(option.Id, $"{path}.options");
            if (!ids.Add(option.Id))
            {
                throw Invalid($"{path}.options", "identifiant d’option dupliqué");
            }
        }

        if (control.Expected is not null
            && (!IsCanonicalId(control.Expected)
                || !ids.Contains(control.Expected)))
        {
            throw Invalid($"{path}.expected", "l’option attendue n’existe pas");
        }
    }

    private static string? NormalizeAndValidateReferences(
        string? value,
        string path,
        DeckSection section,
        IReadOnlyDictionary<string, DeckElementV2> elements,
        HashSet<string> referencedIds)
    {
        if (value is null)
        {
            return null;
        }

        var visible = new StringBuilder();
        foreach (var token in ReadMarkdown(value, path))
        {
            if (token.Kind == DeckMarkdownKind.Reference)
            {
                var idText = token.Value;
                if (!IsCanonicalId(idText)
                    || !elements.TryGetValue(idText, out var element)
                    || element.Section != section)
                {
                    throw Invalid(path, $"la référence « {idText} » est inconnue ou dans la mauvaise section");
                }

                if (!referencedIds.Add(idText))
                {
                    throw Invalid(path, $"l’élément « {idText} » est référencé plusieurs fois");
                }
            }
            else if (token.Kind != DeckMarkdownKind.ListMarker)
            {
                visible.Append(token.Value);
            }
        }

        return visible.ToString();
    }

    private static void ValidateInstructions(string? value, string path)
    {
        if (value is null)
        {
            return;
        }

        if (ReadMarkdown(value, path).Any(token => token.Kind == DeckMarkdownKind.Reference))
        {
            throw Invalid(path, "les consignes ne peuvent pas insérer d’éléments");
        }
    }

    private static IReadOnlyList<DeckMarkdownToken> ReadMarkdown(string value, string path)
    {
        try
        {
            return DeckMarkdown.Parse(value);
        }
        catch (InvalidDataException exception)
        {
            throw Invalid(path, exception.Message);
        }
    }

    private static bool HasVisibleText(string? value) => !string.IsNullOrWhiteSpace(value);

    private static void ValidateUid(string? uid, string path)
    {
        if (!Guid.TryParseExact(uid, "D", out var parsed)
            || !string.Equals(uid, parsed.ToString("D"), StringComparison.Ordinal))
        {
            throw Invalid(path, "l’UID doit être un GUID canonique au format D");
        }
    }

    private static void ValidateId(string? id, string path)
    {
        if (!IsCanonicalId(id))
        {
            throw Invalid(path, "l’identifiant doit être canonique en majuscules ASCII");
        }
    }

    private static bool IsCanonicalId(string? value) =>
        !string.IsNullOrEmpty(value)
        && IsAsciiAlphaNumeric(value[0])
        && IsAsciiAlphaNumeric(value[^1])
        && value.All(character =>
            IsAsciiAlphaNumeric(character) || character is '_' or '-')
        && value == value.ToUpperInvariant();

    private static bool IsAsciiAlphaNumeric(char value) =>
        value is >= 'A' and <= 'Z' or >= '0' and <= '9';

    private static void ValidateFieldLength(string? value, string path)
    {
        if (value is not null && CountCharacters(value) > DeckV2Parser.MaximumFieldCharacters)
        {
            throw Invalid(path, $"un champ ne peut pas dépasser {DeckV2Parser.MaximumFieldCharacters} caractères");
        }
    }

    private static int CountCharacters(string value) => value.EnumerateRunes().Count();

    private static InvalidDataException Invalid(string path, string detail) =>
        new($"{path}: {detail}");
}
