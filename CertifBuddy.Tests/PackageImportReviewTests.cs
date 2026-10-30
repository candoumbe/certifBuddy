using System.Text;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class PackageImportReviewTests
{
    [TestMethod]
    public void Review_BlankFieldsReportCardPathsAndBlockConfirmation()
    {
        var review = CreateReview(
            """{"question":"  ","answer":"\t"}""",
            """{"question":"Q","answer":"A"}""");

        Assert.AreEqual(1, review.AcceptedCount);
        Assert.AreEqual(1, review.ValidCount);
        Assert.AreEqual(0, review.CorrectedCount);
        Assert.AreEqual(0, review.ExcludedCount);
        Assert.AreEqual(1, review.InvalidCount);
        Assert.IsFalse(review.CanConfirm);
        StringAssert.Contains(review.Cards[0].QuestionDiagnostic, "$.cards[0].question");
        StringAssert.Contains(review.Cards[0].AnswerDiagnostic, "$.cards[0].answer");
        StringAssert.Contains(review.Cards[0].Status, "Invalide");
    }

    [TestMethod]
    public void Review_CorrectingRequiredFieldsUpdatesDiagnosticsAndSummary()
    {
        var review = CreateReview("""{"question":"","answer":"  "}""");
        var summaryChanged = false;
        review.PropertyChanged += (_, eventArgs) =>
            summaryChanged |= eventArgs.PropertyName == nameof(review.Summary);

        review.Cards[0].Question = "Question corrigée";
        review.Cards[0].Answer = "Réponse corrigée";

        Assert.IsTrue(review.CanConfirm);
        Assert.AreEqual(1, review.AcceptedCount);
        Assert.AreEqual(0, review.ValidCount);
        Assert.AreEqual(1, review.CorrectedCount);
        Assert.AreEqual(0, review.InvalidCount);
        Assert.AreEqual(string.Empty, review.Cards[0].Diagnostic);
        Assert.AreEqual("Corrigée", review.Cards[0].Status);
        Assert.IsTrue(summaryChanged);
        StringAssert.Contains(review.Summary, "1 corrigée");
    }

    [TestMethod]
    public void Review_ExcludingInvalidCardAllowsConfirmationOfRemainingCards()
    {
        var review = CreateReview(
            """{"question":"Q invalide","answer":" "}""",
            """{"question":"Q valide","answer":"A valide"}""");
        var cardChanged = false;
        review.PropertyChanged += (_, eventArgs) =>
            cardChanged |= eventArgs.PropertyName == nameof(review.CanConfirm);

        review.Cards[0].IsExcluded = true;

        Assert.IsTrue(review.CanConfirm);
        Assert.AreEqual(1, review.AcceptedCount);
        Assert.AreEqual(1, review.ValidCount);
        Assert.AreEqual(0, review.CorrectedCount);
        Assert.AreEqual(1, review.ExcludedCount);
        Assert.AreEqual(0, review.InvalidCount);
        Assert.IsTrue(cardChanged);
        Assert.AreEqual("Exclue", review.Cards[0].Status);
    }

    [TestMethod]
    public void Review_ConfirmCreatesOnlyCorrectedAndRetainedCardsInSourceOrder()
    {
        var package = Parse(
            """{"question":"Q1","answer":"A1","tags":["premier"]}""",
            """{"question":"","answer":"A2"}""",
            """{"question":"Q3","answer":"A3","tags":["troisième"]}""");
        var sourceQuestion = package.Cards[1].Question;
        var review = new PackageImportReview(package);
        review.Cards[1].Question = "Question corrigée";
        review.Cards[2].IsExcluded = true;
        var importedAt = new DateTimeOffset(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

        var records = review.CreateRecords("Paquet vérifié", importedAt);

        Assert.AreEqual("Paquet vérifié", records.Package.Name);
        Assert.HasCount(2, records.Cards);
        Assert.AreEqual("Q1", records.Cards[0].Question);
        Assert.AreEqual("A1", records.Cards[0].Answer);
        CollectionAssert.AreEqual(new[] { "premier" }, records.Cards[0].Tags.ToArray());
        Assert.AreEqual("Question corrigée", records.Cards[1].Question);
        Assert.AreEqual("A2", records.Cards[1].Answer);
        Assert.AreEqual(0, records.Cards[0].Position);
        Assert.AreEqual(1, records.Cards[1].Position);
        Assert.AreEqual(sourceQuestion, package.Cards[1].Question);
        Assert.AreEqual(1, review.CorrectedCount);
        Assert.AreEqual(1, review.ExcludedCount);
    }

    [TestMethod]
    public void Review_ImageOnlyQuestionIsValidAndPreservesImageOnConfirmation()
    {
        var image = CardImageTestData.Png;
        var package = Parse(
            $$"""{"image":"{{Convert.ToBase64String(image)}}","answer":"Réponse"}""");
        var review = new PackageImportReview(package);

        Assert.IsTrue(review.Cards[0].HasImage);
        Assert.AreEqual(string.Empty, review.Cards[0].QuestionDiagnostic);
        Assert.IsTrue(review.CanConfirm);

        var records = review.CreateRecords("Paquet illustré", DateTimeOffset.UtcNow);

        Assert.AreEqual(string.Empty, records.Cards[0].Question);
        CollectionAssert.AreEqual(image, records.Cards[0].ImageData);
    }

    [TestMethod]
    public void Review_PreservesAnswerImageOnConfirmation()
    {
        var image = CardImageTestData.Png;
        var package = Parse(
            $$"""{"question":"Question","answer":"Réponse","answerImage":"{{Convert.ToBase64String(image)}}"}""");
        var review = new PackageImportReview(package);

        Assert.IsTrue(review.Cards[0].HasAnswerImage);
        var records = review.CreateRecords("Paquet illustré", DateTimeOffset.UtcNow);

        CollectionAssert.AreEqual(image, records.Cards[0].AnswerImageData);
    }

    [TestMethod]
    public void Review_CannotConfirmWhenCardsAreInvalidOrAllExcluded()
    {
        var review = CreateReview("""{"question":"","answer":"A"}""");

        Assert.ThrowsExactly<InvalidOperationException>(
            () => review.CreateRecords("Paquet", DateTimeOffset.UtcNow));

        review.Cards[0].IsExcluded = true;

        Assert.IsFalse(review.CanConfirm);
        Assert.AreEqual(0, review.AcceptedCount);
        Assert.AreEqual(1, review.ExcludedCount);
        Assert.ThrowsExactly<InvalidOperationException>(
            () => review.CreateRecords("Paquet", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void Review_EditingCardBackToOriginalRemovesCorrectedCount()
    {
        var review = CreateReview("""{"question":"","answer":"A"}""");
        var card = review.Cards[0];

        card.Question = "Question réparée";
        Assert.AreEqual(1, review.CorrectedCount);

        card.Question = string.Empty;

        Assert.AreEqual(0, review.CorrectedCount);
        Assert.AreEqual(1, review.InvalidCount);
        Assert.IsFalse(review.CanConfirm);
    }

    [TestMethod]
    public void Review_CorrectingCardDoesNotChangeSourceJson()
    {
        var source = Encoding.UTF8.GetBytes("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Source","cards":[
              {"question":"","answer":"Réponse"}
            ]}
            """);
        var originalSource = source.ToArray();
        var review = new PackageImportReview(new PackageImportParser().Parse(source));

        review.Cards[0].Question = "Question corrigée";

        CollectionAssert.AreEqual(originalSource, source);
    }

    [TestMethod]
    public void Review_EnglishLocalizesPreviewWithoutChangingImportedContent()
    {
        var package = Parse(
            """{"question":"  ","answer":"Réponse"}""",
            """{"question":"Question valide","answer":"Answer"}""");
        var review = new PackageImportReview(package, "en");

        Assert.AreEqual("Card 1", review.Cards[0].DisplayLabel);
        Assert.AreEqual("Invalid — correct the question and answer, or exclude this card.", review.Cards[0].Status);
        Assert.AreEqual(
            "$.cards[0].question: the question must contain text or an image.",
            review.Cards[0].QuestionDiagnostic);
        Assert.AreEqual(
            "1 accepted (1 valid, 0 corrected), 0 excluded, 1 invalid out of 2 cards.",
            review.Summary);

        review.Cards[0].Question = "Corrected question";

        Assert.AreEqual("  ", package.Cards[0].Question);
        Assert.AreEqual("Réponse", package.Cards[0].Answer);
        Assert.AreEqual("Corrected question", review.Cards[0].Question);
    }

    private static PackageImportReview CreateReview(params string[] cards) =>
        new(Parse(cards));

    private static ImportedPackage Parse(params string[] cards)
    {
        var json = $$"""
            {"format":"certif-buddy","schemaVersion":1,"title":"À vérifier","cards":[
              {{string.Join(",", cards)}}
            ]}
            """;
        return new PackageImportParser().Parse(Encoding.UTF8.GetBytes(json));
    }
}
