using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckExportTests : LocalStoreTestBase
{
    [TestMethod]
    public void DownloadableTemplate_CompilesIntoAnImportableDeckWithWorkingReferences()
    {
        var source = new DeckV2Parser().Parse(
            System.Text.Encoding.UTF8.GetBytes(DeckImportTemplate.CreateYaml()), TestDirectory);
        var deck = BdeckSerializer.Read(BdeckSerializer.Write(source));
        var records = ImportedPackage.FromDeckV2(deck).CreateRecords(deck.Title, Utc(2026, 11, 12, 12));
        Store.ApplyDeckImport(records);

        var storedCards = Store.GetCards(deck.Uid);
        Assert.HasCount(deck.Cards.Count, storedCards);
        var content = storedCards[1].DeckContent;
        Assert.IsNotNull(content);
        Assert.IsInstanceOfType<DeckChoiceControlV2>(content.Elements.Single());
    }

    [TestMethod]
    public void FromRecords_PreservesStableLocalUidsAndLiteralContent()
    {
        var data = CreatePackageData(1);
        var original = data.Cards[0] with
        {
            Question = "*literal* {{id}} `code`",
            Answer = "Answer",
            Explanation = "**explanation**",
            ImageData = CardImageTestData.Png,
            AnswerImageData = CardImageTestData.Png
        };
        Store.CreatePackage(data.Package, [original], data.Package.CreatedAt);
        var storedCards = Store.GetCards(data.Package.Id);
        var deck = DeckContentFactory.FromRecords(data.Package, storedCards);
        var imported = BdeckSerializer.Read(BdeckSerializer.Write(deck));

        Assert.AreEqual(data.Package.Id.ToUpperInvariant(), imported.Uid);
        Assert.AreEqual(original.Id.ToUpperInvariant(), imported.Cards[0].Uid);
        Assert.AreEqual(original.Question,
            string.Concat(DeckMarkdown.Parse(imported.Cards[0].Question).Select(token => token.Value)));
        Assert.AreEqual("Answer\n\n**explanation**",
            string.Concat(DeckMarkdown.Parse(imported.Cards[0].Answer).Select(token => token.Value)));
        Assert.HasCount(2, imported.Cards[0].Elements.OfType<DeckImageV2>());
        var second = DeckContentFactory.FromRecords(data.Package, Store.GetCards(data.Package.Id));
        Assert.AreEqual(deck.Uid, second.Uid);
        Assert.AreEqual(deck.Cards[0].Uid, second.Cards[0].Uid);
    }

    [TestMethod]
    public void FromRecords_DoesNotFlattenExistingV2ControlsOrReescapeTheirText()
    {
        var data = CreatePackageData(1);
        var content = new DeckCardV2(data.Cards[0].Uid, "`code`", "**bold**", null,
            [new DeckCheckboxV2("OPTION", "Option", true)], ["tag"]);
        var card = data.Cards[0] with { DeckContent = content };
        var deck = DeckContentFactory.FromRecords(data.Package, [card]);

        Assert.AreEqual(content with { Uid = content.Uid.ToUpperInvariant() }, deck.Cards[0]);
        var compiled = BdeckSerializer.Read(BdeckSerializer.Write(deck));
        Assert.AreEqual("**bold**", compiled.Cards[0].Question);
        Assert.IsInstanceOfType<DeckCheckboxV2>(compiled.Cards[0].Elements[0]);
    }

    [TestMethod]
    public void FromRecords_RejectsAmbiguousLanguagesRatherThanGuessing()
    {
        var data = CreatePackageData(2);
        var cards = new[] { data.Cards[0] with { Language = "fr" }, data.Cards[1] with { Language = "en" } };
        Assert.ThrowsExactly<InvalidDataException>(() => DeckContentFactory.FromRecords(data.Package, cards));
        Assert.AreEqual("fr", DeckContentFactory.FromRecords(data.Package with { Language = "fr" }, cards).Language);
    }
}
