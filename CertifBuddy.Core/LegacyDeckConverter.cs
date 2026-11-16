namespace CertifBuddy.Core;

public static class LegacyDeckConverter
{
    /// <summary>
    /// Converts v1 JSON to a validated deck with new identities, without importing local review history.
    /// Text is escaped for literal display; control labels remain plain text.
    /// </summary>
    /// <param name="jsonUtf8">The original Certif Buddy v1 JSON document.</param>
    /// <param name="language">An explicit deck language, required when source languages differ.</param>
    public static DeckV2 Convert(ReadOnlySpan<byte> jsonUtf8, string? language = null)
    {
        var source = new PackageImportParser().Parse(jsonUtf8);
        var languages = source.Cards.Select(card => card.Language)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (language is null && languages.Length > 1)
        {
            throw new InvalidDataException("Une langue explicite est requise pour convertir ce deck legacy.");
        }

        var deck = new DeckV2(
            Guid.NewGuid().ToString("D"),
            source.Title,
            language ?? languages.SingleOrDefault(),
            source.Cards.Select(ConvertCard).ToArray());
        DeckV2Validator.Validate(deck);
        return deck;
    }

    private static DeckCardV2 ConvertCard(ImportedCard card)
    {
        var elements = new List<DeckElementV2>();
        if (card.ImageData is { } questionImage)
        {
            elements.Add(new DeckImageV2("QUESTIONIMAGE", DeckSection.Question,
                questionImage[0] == 0x89 ? "question.png" : "question.jpg", null, questionImage.ToArray()));
        }

        if (card.AnswerImageData is { } answerImage)
        {
            elements.Add(new DeckImageV2("ANSWERIMAGE", DeckSection.Answer,
                answerImage[0] == 0x89 ? "answer.png" : "answer.jpg", null, answerImage.ToArray()));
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

        var answer = card.Answer;
        if (!string.IsNullOrWhiteSpace(card.Explanation))
        {
            answer = string.IsNullOrWhiteSpace(answer)
                ? card.Explanation
                : answer + "\n\n" + card.Explanation;
        }

        return new DeckCardV2(
            Guid.NewGuid().ToString("D"),
            null,
            DeckMarkdown.EscapeLiteral(card.Question),
            DeckMarkdown.EscapeLiteral(answer),
            elements,
            card.Tags.ToArray());
    }
}
