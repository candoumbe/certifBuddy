using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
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

    [TestMethod]
    public void ValidateAndNormalize_AcceptsImageOnlyQuestionAndCopiesImageData()
    {
        var image = CardImageTestData.Png;
        var normalized = CardContentValidator.ValidateAndNormalize(
            new CardContent("", "Answer", null, null, [])
            {
                ImageData = image,
                AnswerImageData = image
            });

        Assert.AreEqual(string.Empty, normalized.Question);
        Assert.AreEqual("Answer", normalized.Answer);
        CollectionAssert.AreEqual(image, normalized.ImageData);
        Assert.AreNotSame(image, normalized.ImageData);
        CollectionAssert.AreEqual(image, normalized.AnswerImageData);
        Assert.AreNotSame(image, normalized.AnswerImageData);

        var qcm = CardContentValidator.ValidateAndNormalize(
            new CardContent("", "", null, null, [])
            {
                Type = CardType.Qcm,
                Choices = [new CardChoice("Correct", true), new CardChoice("Incorrect", false)],
                ImageData = image
            });
        Assert.AreEqual(string.Empty, qcm.Question);
        Assert.AreEqual("Correct", qcm.Answer);
    }

    [TestMethod]
    public void ValidateAndNormalize_RejectsImageWithoutQuestionTextOrInvalidImageBytes()
    {
        var missingQuestion = Assert.ThrowsExactly<ArgumentException>(() =>
            CardContentValidator.ValidateAndNormalize(
                new CardContent(" ", "Answer", null, null, [])));
        Assert.AreEqual("question", missingQuestion.ParamName);

        var invalidImage = Assert.ThrowsExactly<ArgumentException>(() =>
            CardContentValidator.ValidateAndNormalize(
                new CardContent("Question", "Answer", null, null, [])
                {
                    ImageData = [0x00, 0x01]
                }));
        Assert.AreEqual("image", invalidImage.ParamName);

        var invalidAnswerImage = Assert.ThrowsExactly<ArgumentException>(() =>
            CardContentValidator.ValidateAndNormalize(
                new CardContent("Question", "Answer", null, null, [])
                {
                    AnswerImageData = [0x00, 0x01]
                }));
        Assert.AreEqual("answerImage", invalidAnswerImage.ParamName);
    }

    [TestMethod]
    public void ValidateAndNormalize_EnforcesQuestionImageSizeLimit()
    {
        var image = new byte[CardImageValidator.MaximumImageSizeBytes + 1];
        CardImageTestData.Png.AsSpan(0, 8).CopyTo(image);

        var exception = Assert.ThrowsExactly<ArgumentException>(() =>
            CardContentValidator.ValidateAndNormalize(
                new CardContent("Question", "Answer", null, null, [])
                {
                    ImageData = image
                }));

        Assert.AreEqual("image", exception.ParamName);
    }

    [TestMethod]
    public void ValidateAndNormalize_RejectsImageAbovePixelLimit()
    {
        using var bitmap = new Bitmap(4001, 4000);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);

        var image = stream.ToArray();
        var error = CardImageValidator.GetValidationError(image);

        Assert.AreEqual(UiText.Get("ParserImagePixelCount", "fr"), error);
    }

    [TestMethod]
    public void ValidateAndNormalize_RejectsImageThatCannotBeDecoded()
    {
        var image = CardImageTestData.Png[..41];

        Assert.IsNotNull(CardImageValidator.GetValidationError(image));
    }
}
