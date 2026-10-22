using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class CardContentValidatorTests
{
    [TestMethod]
    public void ValidateAndNormalize_RejectsInvalidFields()
    {
        var cases = new[]
        {
            (new CardContent(" ", "answer", null, null, []), "question"),
            (new CardContent("question", "\t", null, null, []), "answer"),
            (new CardContent("question", "answer", null, "en--US", []), "language"),
            (new CardContent("question", "answer", null, null, [new string('x', 65)]), "tags"),
            (new CardContent("question", "answer", null, null, Enumerable.Range(0, 21)
                .Select(index => $"tag-{index}")
                .ToArray()), "tags")
        };

        foreach (var (content, expectedField) in cases)
        {
            var exception = Assert.ThrowsExactly<ArgumentException>(
                () => CardContentValidator.ValidateAndNormalize(content));
            Assert.AreEqual(expectedField, exception.ParamName);
        }
    }

    [TestMethod]
    public void ValidateAndNormalize_TrimsAndDeduplicatesOptionalTags()
    {
        var normalized = CardContentValidator.ValidateAndNormalize(
            new CardContent("Question", "Answer", " ", "fr-CA", [" tag ", "TAG"]));

        Assert.AreEqual("Question", normalized.Question);
        Assert.AreEqual("Answer", normalized.Answer);
        Assert.IsNull(normalized.Explanation);
        Assert.AreEqual("fr-CA", normalized.Language);
        CollectionAssert.AreEqual(new[] { "tag" }, normalized.Tags.ToArray());
        Assert.ThrowsExactly<ArgumentException>(() =>
            CardContentValidator.ValidateAndNormalize(
                new CardContent("Question", "Answer", null, " fr-CA ", [])));
    }

    [TestMethod]
    public void ValidateAndNormalize_AcceptsMaximumTagCountAndLength()
    {
        var tags = Enumerable.Range(0, CardContentValidator.MaximumTagsPerCard)
            .Select(index => $"{new string('x', 63)}{(char)('a' + index)}")
            .ToArray();

        var normalized = CardContentValidator.ValidateAndNormalize(
            new CardContent("Question", "Answer", null, null, tags));

        Assert.HasCount(CardContentValidator.MaximumTagsPerCard, normalized.Tags);
        Assert.IsTrue(normalized.Tags.All(tag => tag.Length == 64));
    }
}
