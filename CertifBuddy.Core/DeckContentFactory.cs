namespace CertifBuddy.Core;

public static class DeckContentFactory
{
    public static DeckCardV2 FromPlainCard(ImportedCard card, string uid)
    {
        var elements = new List<DeckElementV2>();
        if (card.ImageData is { } questionImage)
        {
            elements.Add(new DeckImageV2("QUESTIONIMAGE", DeckSection.Question,
                "question.png", null, questionImage.ToArray()));
        }

        if (card.AnswerImageData is { } answerImage)
        {
            elements.Add(new DeckImageV2("ANSWERIMAGE", DeckSection.Answer,
                "answer.png", null, answerImage.ToArray()));
        }

        if (card.IsQcm)
        {
            if (CardChoices.HasMultipleCorrectAnswers(card.Choices))
            {
                elements.AddRange(card.Choices.Select((choice, index) =>
                    new DeckCheckboxV2($"CHOICE{index + 1}", choice.Text, choice.IsCorrect)));
            }
            else
            {
                var options = card.Choices.Select((choice, index) =>
                    new DeckOptionV2($"OPTION{index + 1}", choice.Text)).ToArray();
                var correctIndex = card.Choices.Select((choice, index) => (choice, index))
                    .Single(item => item.choice.IsCorrect).index;
                elements.Add(new DeckChoiceControlV2("CHOICES", DeckElementKind.Radio,
                    null, options, options[correctIndex].Id));
            }
        }

        var answer = card.IsQcm && string.IsNullOrWhiteSpace(card.Answer)
            ? CardChoices.DeriveAnswer(card.Choices)
            : card.Answer;
        if (!string.IsNullOrWhiteSpace(card.Explanation))
        {
            answer = string.IsNullOrWhiteSpace(answer) ? card.Explanation : answer + "\n\n" + card.Explanation;
        }

        return new DeckCardV2(DeckIdentifier.Normalize(uid, "$.cards.uid"), null,
            DeckText.Escape(card.Question, keepLists: false, slots: false),
            DeckText.Escape(answer, keepLists: false, slots: false), elements, card.Tags.ToArray());
    }

    public static DeckV2 FromRecords(PackageRecord package, IReadOnlyList<CardRecord> cards)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(cards);
        if (cards.Any(card => !string.Equals(card.PackageId, package.Id, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("All cards must belong to the exported package.", nameof(cards));
        }

        var languages = cards.Select(card => card.Language).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (package.Language is null && languages.Length > 1)
        {
            throw new InvalidDataException(UiText.Get("DeckMixedLanguages"));
        }

        var deck = new DeckV2(DeckIdentifier.Normalize(package.Id, "$.uid"), package.Name, package.Language ?? languages.SingleOrDefault(),
            cards.OrderBy(card => card.Position).Select(card => card.DeckContent is { } content
                ? content with { Uid = DeckIdentifier.Normalize(content.Uid, "$.cards.uid") }
                : FromPlainCard(new ImportedCard(card.Question, card.Answer, card.Explanation, card.Language, card.Tags)
                {
                    Type = card.Type,
                    Choices = card.Choices,
                    ImageData = card.ImageData,
                    AnswerImageData = card.AnswerImageData
                }, card.Uid)).ToArray());
        DeckV2Validator.Validate(deck);
        return deck;
    }
}
