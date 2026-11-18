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
            throw Invalid("$.title", "le titre ne peut pas être vide", "DECK_TITLE_INVALID");
        }

        if (deck.Language is { } language
            && (CountCharacters(language) is < 2 or > 255
                || !LanguageTagValidator.IsValid(language)))
        {
            throw Invalid("$.language", "la balise BCP 47 est invalide", "DECK_LANGUAGE_INVALID");
        }

        if (deck.Cards is null || deck.Cards.Count is < 1 or > DeckV2Parser.MaximumCards)
        {
            throw Invalid("$.cards", $"le deck doit contenir de 1 à {DeckV2Parser.MaximumCards} cartes", "DECK_CARD_COUNT_INVALID");
        }

        var cardUids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var totalImageBytes = 0L;
        for (var index = 0; index < deck.Cards.Count; index++)
        {
            var card = deck.Cards[index]
                ?? throw Invalid($"$.cards[{index}]", "la carte ne peut pas être nulle", "BDECK_INVALID");
            try
            {
                ValidateCard(card, index, ref totalImageBytes, validateBusiness);
                if (!cardUids.Add(card.Uid))
                {
                    throw Invalid($"$.cards[{index}].uid", "UID de carte dupliqué dans le deck", "UID_DUPLICATE");
                }
            }
            catch (InvalidDataException exception) when (DeckDiagnostics.Get(exception) is { } diagnostic)
            {
                DeckDiagnostics.Attach(exception, diagnostic with { Card = new DeckDiagnosticCard(index, card.Uid) });
                throw;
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
            throw Invalid($"{path}.elements", "la liste d’éléments est invalide", "ELEMENT_COUNT_INVALID");
        }

        if (card.Tags is null || card.Tags.Count > CardContentValidator.MaximumTagsPerCard)
        {
            throw Invalid($"{path}.tags", "la liste de tags est invalide", "TAG_INVALID");
        }

        foreach (var tag in card.Tags)
        {
            if (string.IsNullOrWhiteSpace(tag) || CountCharacters(tag) > 64)
            {
                throw Invalid($"{path}.tags", "un tag doit contenir de 1 à 64 caractères", "TAG_INVALID");
            }
        }

        var elements = new Dictionary<string, DeckElementV2>(StringComparer.Ordinal);
        for (var elementIndex = 0; elementIndex < card.Elements.Count; elementIndex++)
        {
            var element = card.Elements[elementIndex]
                ?? throw Invalid($"{path}.elements[{elementIndex}]", "l’élément ne peut pas être nul", "ELEMENT_INVALID");
            var elementPath = $"{path}.elements[{elementIndex}]";
            ValidateId(element.Id, $"{elementPath}.id");
            if (!elements.TryAdd(element.Id, element))
            {
                throw Invalid($"{elementPath}.id", "identifiant d’élément dupliqué", "IDENTIFIER_DUPLICATE");
            }

            if (!Enum.IsDefined(element.Kind))
            {
                throw Invalid(elementPath, "type d’élément inconnu", "ELEMENT_KIND_UNSUPPORTED");
            }

            if (!Enum.IsDefined(element.Section))
            {
                throw Invalid(elementPath, "section d’élément inconnue", "ELEMENT_SECTION_INVALID");
            }

            switch (element)
            {
                case DeckImageV2 image:
                    if (image.Kind != DeckElementKind.Image)
                    {
                        throw Invalid(elementPath, "le type de l’image est incohérent", "ELEMENT_KIND_UNSUPPORTED");
                    }

                    if (string.IsNullOrWhiteSpace(image.AssetName))
                    {
                        throw Invalid(elementPath, "déclaration d’image invalide", "ELEMENT_INVALID");
                    }

                    if (image.ImageData is null)
                    {
                        throw Invalid(elementPath, "image absente", "IMAGE_INVALID");
                    }

                    if (CardImageValidator.GetValidationDiagnostic(image.ImageData) is { } imageError)
                    {
                        throw Invalid(elementPath, imageError.Message, imageError.Code);
                    }

                    totalImageBytes += image.ImageData.Length;
                    if (totalImageBytes > DeckV2Parser.MaximumTotalImageBytes)
                    {
                        throw Invalid($"{path}.elements", "les images cumulées dépassent 50 Mio", "IMAGE_TOTAL_SIZE_EXCEEDED");
                    }

                    break;
                case DeckCheckboxV2 checkbox:
                    if (checkbox.Kind != DeckElementKind.Checkbox)
                    {
                        throw Invalid(elementPath, "le type de la case à cocher est incohérent", "ELEMENT_KIND_UNSUPPORTED");
                    }

                    if (checkbox.Section != DeckSection.Question)
                    {
                        throw Invalid(elementPath, "la section de la case à cocher est invalide", "ELEMENT_SECTION_INVALID");
                    }

                    if (string.IsNullOrWhiteSpace(checkbox.Label))
                    {
                        throw Invalid(elementPath, "la case à cocher est invalide", "ELEMENT_INVALID");
                    }

                    break;
                case DeckChoiceControlV2 control:
                    ValidateControl(control, elementPath);
                    break;
                default:
                    throw Invalid(elementPath, "type d’élément inconnu", "ELEMENT_KIND_UNSUPPORTED");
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
            throw Invalid($"{path}.question", "la question composée est vide", "QUESTION_EMPTY");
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
            throw Invalid($"{path}.answer", "la réponse composée est vide et ne peut pas être générée", "ANSWER_UNAVAILABLE");
        }
    }

    private static void ValidateControl(DeckChoiceControlV2 control, string path)
    {
        if (control.Section != DeckSection.Question)
        {
            throw Invalid(path, "la section du contrôle est invalide", "ELEMENT_SECTION_INVALID");
        }

        if (control.Kind is not (DeckElementKind.Radio or DeckElementKind.Select))
        {
            throw Invalid(path, "le type du contrôle est invalide", "ELEMENT_KIND_UNSUPPORTED");
        }

        if (!Enum.IsDefined(control.Layout)
            || (control.Kind != DeckElementKind.Radio && control.Layout != DeckRadioLayout.Stacked))
        {
            throw Invalid($"{path}.layout", "la disposition du groupe radio est invalide", "ELEMENT_INVALID");
        }

        if (control.Options is null || control.Options.Count is < 2 or > DeckV2Parser.MaximumOptionsPerControl)
        {
            throw Invalid($"{path}.options", "le nombre d’options est invalide", "OPTION_COUNT_INVALID");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var option in control.Options)
        {
            if (option is null || string.IsNullOrWhiteSpace(option.Label))
            {
                throw Invalid($"{path}.options", "chaque option doit avoir un libellé", "OPTION_LABEL_INVALID");
            }

            ValidateId(option.Id, $"{path}.options");
            if (!ids.Add(option.Id))
            {
                throw Invalid($"{path}.options", "identifiant d’option dupliqué", "IDENTIFIER_DUPLICATE");
            }
        }

        if (control.Expected is not null
            && (!IsCanonicalId(control.Expected)
                || !ids.Contains(control.Expected)))
        {
            throw Invalid($"{path}.expected", "l’option attendue n’existe pas", "EXPECTED_OPTION_UNKNOWN");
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
                if (!IsCanonicalId(idText))
                {
                    throw Invalid(path, "l’identifiant référencé doit être canonique", "IDENTIFIER_INVALID");
                }

                if (!elements.TryGetValue(idText, out var element))
                {
                    throw Invalid(path, $"la référence « {idText} » est inconnue", "REFERENCE_UNKNOWN");
                }

                if (element.Section != section)
                {
                    throw Invalid(path, $"la référence « {idText} » est dans la mauvaise section", "REFERENCE_SECTION_MISMATCH");
                }

                if (!referencedIds.Add(idText))
                {
                    throw Invalid(path, $"l’élément « {idText} » est référencé plusieurs fois", "REFERENCE_DUPLICATE");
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
            throw Invalid(path, "les consignes ne peuvent pas insérer d’éléments", "INSTRUCTIONS_REFERENCE_FORBIDDEN");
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
            throw Invalid(path, exception.Message, "MARKDOWN_REFERENCE_MALFORMED");
        }
    }

    private static bool HasVisibleText(string? value) => !string.IsNullOrWhiteSpace(value);

    private static void ValidateUid(string? uid, string path)
    {
        if (!DeckIdentifier.IsValid(uid))
        {
            throw Invalid(path, "l’UID doit respecter les règles d’identifiant ASCII", "UID_INVALID");
        }
    }

    private static void ValidateId(string? id, string path)
    {
        if (!IsCanonicalId(id))
        {
            throw Invalid(path, "l’identifiant doit être canonique en majuscules ASCII", "IDENTIFIER_INVALID");
        }
    }

    private static bool IsCanonicalId(string? value) =>
        DeckIdentifier.IsValid(value)
        && value == value.ToUpperInvariant();

    private static void ValidateFieldLength(string? value, string path)
    {
        if (value is not null && CountCharacters(value) > DeckV2Parser.MaximumFieldCharacters)
        {
            throw Invalid(path, $"un champ ne peut pas dépasser {DeckV2Parser.MaximumFieldCharacters} caractères", "FIELD_TOO_LONG");
        }
    }

    private static int CountCharacters(string value) => value.EnumerateRunes().Count();

    private static InvalidDataException Invalid(string path, string detail, string code) =>
        DeckDiagnostics.Invalid(code, detail, path);
}
