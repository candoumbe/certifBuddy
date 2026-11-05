using System.Text;
using System.Text.Json;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class QcmCardTests : LocalStoreTestBase
{
    private static readonly CardChoice[] SingleAnswerChoices =
    [
        new("3", false),
        new("4", true),
        new("5", false)
    ];

    private static readonly CardChoice[] MultipleAnswerChoices =
    [
        new("1", false),
        new("2", true),
        new("3", false),
        new("4", true)
    ];

    [TestMethod]
    public void Parse_QcmWithoutAnswer_DerivesAnswerFromCorrectChoices()
    {
        var package = Parse("""
            {"type":"qcm","question":"Q","choices":[
              {"text":" 1 "},{"text":"2","correct":true},{"text":"4","correct":true}
            ]}
            """);

        var card = package.Cards[0];
        Assert.AreEqual(CardType.Qcm, card.Type);
        CollectionAssert.AreEqual(
            new[] { new CardChoice("1", false), new CardChoice("2", true), new CardChoice("4", true) },
            card.Choices.ToArray());
        Assert.AreEqual("2\n4", card.Answer);
        Assert.IsFalse(CardChoices.HasCustomAnswer(card.Type, card.Answer, card.Choices));
    }

    [TestMethod]
    public void Parse_QcmWithAnswer_KeepsCustomAnswer()
    {
        var card = Parse("""
            {"type":"QCM","question":"Q","answer":"Because","choices":[
              {"text":"A","correct":true},{"text":"B","correct":false}
            ]}
            """).Cards[0];

        Assert.AreEqual("Because", card.Answer);
        Assert.IsTrue(CardChoices.HasCustomAnswer(card.Type, card.Answer, card.Choices));
    }

    [TestMethod]
    public void Parse_ExplicitCardType_IsAFreeAnswerCard()
    {
        var card = Parse("""{"type":"Card","question":"Q","answer":"A"}""").Cards[0];

        Assert.AreEqual(CardType.Card, card.Type);
        Assert.IsEmpty(card.Choices);
    }

    [TestMethod]
    [DataRow("""{"type":"choix","question":"Q","answer":"A"}""", "$.cards[0].type")]
    [DataRow("""{"type":1,"question":"Q","answer":"A"}""", "$.cards[0].type")]
    [DataRow("""{"type":"QCM","question":"Q"}""", "$.cards[0].choices")]
    [DataRow("""{"question":"Q","answer":"A","choices":[{"text":"A","correct":true},{"text":"B"}]}""", "$.cards[0].choices")]
    [DataRow("""{"type":"QCM","question":"Q","choices":[{"text":"A","correct":true}]}""", "$.cards[0].choices")]
    [DataRow("""{"type":"QCM","question":"Q","choices":[{"text":"A"},{"text":"B"}]}""", "$.cards[0].choices")]
    [DataRow("""{"type":"QCM","question":"Q","choices":[{"text":"A","correct":true},{"text":" a "}]}""", "$.cards[0].choices")]
    [DataRow("""{"type":"QCM","question":"Q","choices":[{"text":"A","correct":true},{"text":"  "}]}""", "$.cards[0].choices")]
    [DataRow("""{"type":"QCM","question":"Q","choices":[{"text":"A","correct":"yes"},{"text":"B"}]}""", "$.cards[0].choices[0].correct")]
    [DataRow("""{"type":"QCM","question":"Q","choices":[{"text":"A","correct":true},{"label":"B"}]}""", "$.cards[0].choices[1].label")]
    [DataRow("""{"type":"QCM","question":"Q","choices":["A","B"]}""", "$.cards[0].choices[0]")]
    [DataRow("""{"type":"QCM","question":"Q","choices":{}}""", "$.cards[0].choices")]
    public void Parse_InvalidQcm_ReportsPath(string cardJson, string expectedPath)
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse(cardJson));

        StringAssert.StartsWith(exception.Message, expectedPath + " : ");
    }

    [TestMethod]
    public void Parse_TooManyChoices_IsRejected()
    {
        var choices = string.Join(",", Enumerable.Range(0, CardChoices.MaximumChoices + 1)
            .Select(index => $$"""{"text":"{{index}}","correct":{{(index == 0 ? "true" : "false")}}}"""));

        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => Parse($$"""{"type":"QCM","question":"Q","choices":[{{choices}}]}"""));

        StringAssert.Contains(exception.Message, "entre 2 et 10 choix");
    }

    [TestMethod]
    public void Parse_InvalidQcmInEnglish_TranslatesDiagnostic()
    {
        var json = Wrap("""{"type":"QCM","question":"Q","choices":[{"text":"A"},{"text":"B"}]}""");

        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => new PackageImportParser().Parse(Encoding.UTF8.GetBytes(json), "en"));

        Assert.AreEqual("$.cards[0].choices: at least one choice must be correct.", exception.Message);
    }

    [TestMethod]
    public void HasMultipleCorrectAnswers_SelectsRadioOrCheckboxMode()
    {
        Assert.IsFalse(CardChoices.HasMultipleCorrectAnswers(SingleAnswerChoices));
        Assert.IsTrue(CardChoices.HasMultipleCorrectAnswers(MultipleAnswerChoices));
    }

    [TestMethod]
    [DataRow(true, true, QcmChoiceOutcome.CorrectSelected)]
    [DataRow(false, true, QcmChoiceOutcome.IncorrectSelected)]
    [DataRow(true, false, QcmChoiceOutcome.CorrectMissed)]
    [DataRow(false, false, QcmChoiceOutcome.IncorrectNotSelected)]
    public void Evaluate_ReportsRightWrongAndMissedChoices(
        bool isCorrect,
        bool isSelected,
        QcmChoiceOutcome expected)
    {
        Assert.AreEqual(expected, CardChoices.Evaluate(new CardChoice("A", isCorrect), isSelected));
    }

    [TestMethod]
    public void EditorText_RoundTripsChoicesAndCorrectMarks()
    {
        var text = CardChoices.FormatEditorText(MultipleAnswerChoices);

        Assert.AreEqual("[ ] 1\r\n[x] 2\r\n[ ] 3\r\n[x] 4".ReplaceLineEndings(), text);
        CollectionAssert.AreEqual(MultipleAnswerChoices, CardChoices.ParseEditorText(text).ToArray());
        CollectionAssert.AreEqual(
            new[] { new CardChoice("A", true), new CardChoice("B", false), new CardChoice("C", false) },
            CardChoices.ParseEditorText("[X]A\n\n  B  \n[]C").ToArray());
    }

    [TestMethod]
    public void ValidateAndNormalize_QcmWithBlankAnswer_DerivesAnswerAndTrimsChoices()
    {
        var content = CardContentValidator.ValidateAndNormalize(
            new CardContent("Q", " ", null, null, [])
            {
                Type = CardType.Qcm,
                Choices = [new CardChoice(" A ", true), new CardChoice("B", false)]
            });

        Assert.AreEqual("A", content.Answer);
        CollectionAssert.AreEqual(
            new[] { new CardChoice("A", true), new CardChoice("B", false) },
            content.Choices.ToArray());
    }

    [TestMethod]
    public void ValidateAndNormalize_InvalidChoices_ReportsChoicesParameter()
    {
        var withoutCorrect = new CardContent("Q", "A", null, null, [])
        {
            Type = CardType.Qcm,
            Choices = [new CardChoice("A", false), new CardChoice("B", false)]
        };
        var cardWithChoices = new CardContent("Q", "A", null, null, [])
        {
            Choices = [new CardChoice("A", true), new CardChoice("B", false)]
        };

        Assert.AreEqual("choices", Assert.ThrowsExactly<ArgumentException>(
            () => CardContentValidator.ValidateAndNormalize(withoutCorrect)).ParamName);
        Assert.AreEqual("choices", Assert.ThrowsExactly<ArgumentException>(
            () => CardContentValidator.ValidateAndNormalize(cardWithChoices)).ParamName);
    }

    [TestMethod]
    public void ImportReview_QcmWithBlankAnswer_IsValidAndDerivesAnswer()
    {
        var review = new PackageImportReview(Parse(
            """{"type":"QCM","question":"Q","answer":"Custom","choices":[{"text":"A","correct":true},{"text":"B"}]}"""));
        review.Cards[0].Answer = "";

        Assert.AreEqual(string.Empty, review.Cards[0].AnswerDiagnostic);
        Assert.IsTrue(review.CanConfirm);
        var records = review.CreateRecords("Paquet", Utc(2026, 10, 29, 9));
        Assert.AreEqual("A", records.Cards[0].Answer);
        Assert.AreEqual(CardType.Qcm, records.Cards[0].Type);
    }

    [TestMethod]
    public void ImportedQcm_IsPersistedReloadedAndExportedAsImportableJson()
    {
        var imported = new PackageImportParser().Parse(
            Encoding.UTF8.GetBytes(PackageImportTemplate.CreateJson()));
        var records = imported.CreateRecords(imported.Title, Utc(2026, 10, 29, 9));
        Store.CreatePackages([records]);

        var reopenedStore = new LocalStore(new LocalDatabase(DatabaseFilePath));
        var cards = reopenedStore.GetCards(records.Package.Id);
        Assert.AreEqual(CardType.Card, cards[0].Type);
        Assert.IsEmpty(cards[0].Choices);
        Assert.AreEqual(CardType.Qcm, cards[2].Type);
        CollectionAssert.AreEqual(imported.Cards[2].Choices.ToArray(), cards[2].Choices.ToArray());

        var json = PackageExportSerializer.Serialize(reopenedStore.GetPackage(records.Package.Id)!, cards);
        using var document = JsonDocument.Parse(json);
        var exportedQcm = document.RootElement.GetProperty("cards")[2];
        Assert.AreEqual("QCM", exportedQcm.GetProperty("type").GetString());
        Assert.AreEqual(4, exportedQcm.GetProperty("choices").GetArrayLength());
        Assert.IsFalse(document.RootElement.GetProperty("cards")[0].TryGetProperty("choices", out _));
        var reimported = new PackageImportParser().Parse(json);
        CollectionAssert.AreEqual(cards[2].Choices.ToArray(), reimported.Cards[2].Choices.ToArray());
        Assert.AreEqual(cards[1].Answer, reimported.Cards[1].Answer);
    }

    [TestMethod]
    public void CreateAndUpdateCard_SwitchBetweenQcmAndCard()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));

        var created = Store.CreateCard(
            package.Id,
            new CardContent("Q", "", null, null, []) { Type = CardType.Qcm, Choices = SingleAnswerChoices },
            Utc(2026, 10, 20, 10));
        Assert.AreEqual("4", created.Answer);
        var persisted = Store.GetCards(package.Id).Single(card => card.Id == created.Id);
        Assert.AreEqual(CardType.Qcm, persisted.Type);
        CollectionAssert.AreEqual(SingleAnswerChoices, persisted.Choices.ToArray());

        Assert.IsTrue(Store.UpdateCard(
            created.Id,
            new CardContent("Q", "", null, null, []) { Type = CardType.Qcm, Choices = MultipleAnswerChoices }));
        persisted = Store.GetCards(package.Id).Single(card => card.Id == created.Id);
        CollectionAssert.AreEqual(MultipleAnswerChoices, persisted.Choices.ToArray());
        Assert.AreEqual("2\n4", persisted.Answer);

        Assert.IsTrue(Store.UpdateCard(created.Id, new CardContent("Q", "Free answer", null, null, [])));
        persisted = Store.GetCards(package.Id).Single(card => card.Id == created.Id);
        Assert.AreEqual(CardType.Card, persisted.Type);
        Assert.IsEmpty(persisted.Choices);
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM card_choices;"));
    }

    [TestMethod]
    public void DeleteCard_CascadesToChoices()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var created = Store.CreateCard(
            package.Id,
            new CardContent("Q", "", null, null, []) { Type = CardType.Qcm, Choices = SingleAnswerChoices },
            Utc(2026, 10, 20, 10));

        Assert.IsTrue(Store.DeleteCard(package.Id, created.Id));

        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM card_choices;"));
    }

    [TestMethod]
    public void Migration_FromVersion14_KeepsExistingCardsAsFreeAnswerCards()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        ExecuteSql("""
            DROP TABLE card_choices;
            ALTER TABLE cards DROP COLUMN type;
            ALTER TABLE app_settings DROP COLUMN review_package_percentages;
            ALTER TABLE app_settings DROP COLUMN avatar_size_percent;
            ALTER TABLE app_settings DROP COLUMN bubble_size_percent;
            PRAGMA user_version = 14;
            """);

        new LocalDatabase(DatabaseFilePath).Initialize();
        var migrated = new LocalStore(new LocalDatabase(DatabaseFilePath)).GetCards(package.Id);

        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.HasCount(2, migrated);
        Assert.IsTrue(migrated.All(card => card.Type == CardType.Card && card.Choices.Count == 0));
        Assert.AreEqual("Answer 1", migrated[1].Answer);
    }

    private static ImportedPackage Parse(string cardJson) =>
        new PackageImportParser().Parse(Encoding.UTF8.GetBytes(Wrap(cardJson)));

    private static string Wrap(string cardJson) =>
        $$"""{"format":"certif-buddy","schemaVersion":1,"title":"QCM","cards":[{{cardJson}}]}""";
}
