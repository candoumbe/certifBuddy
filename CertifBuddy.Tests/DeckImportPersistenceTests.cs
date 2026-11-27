using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckImportPersistenceTests : LocalStoreTestBase
{
    [TestMethod]
    public void StalePlainCardEditor_CannotOverwriteImportedOrArchivedCard()
    {
        var (package, cards) = CreatePackageData(2);
        Store.CreatePackage(package, cards, package.CreatedAt);
        var deck = new DeckV2(package.Id, package.Name, "fr",
            [new DeckCardV2(cards[0].Uid, null, "Imported", "Answer", [], [])]);
        Store.ApplyDeckImport(ImportedPackage.FromDeckV2(deck).CreateRecords(deck.Title, Utc(2026, 11, 17, 8)));
        var staleContent = new CardContent("Stale", "Answer", null, null, []);

        Assert.IsFalse(Store.UpdateCard(cards[0].Id, staleContent, requirePlainActive: true));
        Assert.IsFalse(Store.UpdateCard(cards[1].Id, staleContent, requirePlainActive: true));
        var retained = Store.GetCards(package.Id).Single();
        Assert.AreEqual("Imported", retained.Question);
        Assert.IsNotNull(retained.DeckContent);
    }

    [TestMethod]
    public void DraftPreview_DetectsChangesAndRejectsConcurrentEditsWithoutLosingProgress()
    {
        DeckCardV2 Card(string uid, string question) => new(uid, null, question, "A", [], []);
        PackageImportRecords Records(params DeckCardV2[] cards) =>
            ImportedPackage.FromDeckV2(new DeckV2("DECK", "Deck", "fr", cards))
                .CreateRecords("Deck", Utc(2026, 11, 17, 8));
        var first = Records(Card("A", "Initial"), Card("B", "Remove"));
        Store.ApplyDeckImport(first);
        var original = Store.GetCards("DECK")[0];
        var review = Store.StartReview(original.Id, Utc(2026, 11, 17, 9));
        Store.CompleteReview(review.Id, Utc(2026, 11, 17, 9, 1), ReviewOutcome.Good);
        var state = Store.GetReviewState(original.Id);
        var proposal = Records(Card("A", "Updated"), Card("C", "New"));
        var preview = Store.PreviewDeckDraft(proposal);
        CollectionAssert.AreEquivalent(new[] { "modified:A", "added:C", "archived:B" },
            preview.Changes.Select(change => $"{change.Kind}:{change.Uid}").ToArray());
        Assert.AreEqual("Initial", preview.Changes.Single(change => change.Uid == "A").Before!.Question);
        Assert.AreEqual("Updated", preview.Changes.Single(change => change.Uid == "A").After!.Question);

        Store.RenamePackage("DECK", "Concurrent");
        Assert.ThrowsExactly<CertifBuddy.Infrastructure.DeckImportConflictException>(
            () => Store.ApplyDeckImport(proposal, preview.Revision));
        Assert.AreEqual("Concurrent", Store.GetPackage("DECK")!.Name);
        Assert.HasCount(2, Store.GetCards("DECK"));
        var refreshed = Store.PreviewDeckDraft(proposal);
        Store.ApplyDeckImport(proposal, refreshed.Revision);
        Assert.AreEqual(original.Id, Store.GetCards("DECK")[0].Id);
        Assert.AreEqual(state, Store.GetReviewState(original.Id));
        Assert.AreEqual(review.Id, Store.GetReviewEvents("DECK").Single().Id);
        Assert.AreEqual("reactivated", Store.PreviewDeckDraft(first).Changes.Single(change => change.Uid == "B").Kind);
    }

    [TestMethod]
    public void DraftPreview_NewDeckRejectsConcurrentCreation()
    {
        var deck = new DeckV2("NEW", "New", null, [new DeckCardV2("Q1", null, "Q", "A", [], [])]);
        var records = ImportedPackage.FromDeckV2(deck).CreateRecords(deck.Title, Utc(2026, 11, 17, 8));
        var preview = Store.PreviewDeckDraft(records);
        Assert.AreEqual("create", preview.Operation);
        Store.ApplyDeckImport(records);
        Assert.ThrowsExactly<CertifBuddy.Infrastructure.DeckImportConflictException>(
            () => Store.ApplyDeckImport(records, preview.Revision));
    }

    [TestMethod]
    public void ApplyDeckImport_PreservesRadioLayoutAndDefaultsOldStoredCardsToStacked()
    {
        var radio = new DeckChoiceControlV2("RADIO", DeckElementKind.Radio, "Choice",
            [new DeckOptionV2("A", "First"), new DeckOptionV2("B", "Second")], "A");
        var deck = new DeckV2("LAYOUT", "Layout", null,
            [new DeckCardV2("CARD", null, "Q", null, [radio], [])]);
        PackageImportRecords Records(DeckV2 value) =>
            ImportedPackage.FromDeckV2(value).CreateRecords(value.Title, Utc(2026, 11, 17, 8));
        Store.ApplyDeckImport(Records(deck));
        var original = Store.GetCards(deck.Uid).Single();
        Assert.DoesNotContain("\"Layout\"", QueryStrings("SELECT deck_content FROM cards;").Single(),
            "The default must remain compatible with stored cards without Layout.");
        Assert.AreEqual(DeckRadioLayout.Stacked,
            ((DeckChoiceControlV2)original.DeckContent!.Elements[0]).Layout);

        var updated = deck with
        {
            Cards = [deck.Cards[0] with { Elements = [radio with { Layout = DeckRadioLayout.Inline }] }]
        };
        Assert.AreEqual(new DeckImportChangeSummary(0, 1, 0), Store.ApplyDeckImport(Records(updated)));
        var reopenedStore = new CertifBuddy.Infrastructure.LocalStore(
            new CertifBuddy.Infrastructure.LocalDatabase(DatabaseFilePath));
        var restored = reopenedStore.GetCards(deck.Uid).Single();
        Assert.AreEqual(original.Id, restored.Id);
        Assert.AreEqual(DeckRadioLayout.Inline,
            ((DeckChoiceControlV2)restored.DeckContent!.Elements[0]).Layout);
        Assert.AreEqual(new DeckImportChangeSummary(0, 0, 0), reopenedStore.PreviewDeckImport(Records(updated)));
        var exported = BdeckSerializer.Read(BdeckSerializer.Write(new DeckV2(
            deck.Uid, deck.Title, null, [restored.DeckContent])));
        Assert.AreEqual(DeckRadioLayout.Inline,
            ((DeckChoiceControlV2)exported.Cards[0].Elements[0]).Layout);
    }

    [TestMethod]
    public void ApplyDeckImport_MinimalEscapingCountsAsContentChangeButPreservesHistory()
    {
        var deck = new DeckV2("DECK", "Deck", "fr",
            [new DeckCardV2("CARD", null, @"Question\, oui\?", @"Answer\.", [], [])]);
        PackageImportRecords Records(DeckV2 value) =>
            ImportedPackage.FromDeckV2(value).CreateRecords(value.Title, Utc(2026, 11, 17, 8));
        Store.ApplyDeckImport(Records(deck));
        var original = Store.GetCards(deck.Uid).Single();
        var review = Store.StartReview(original.Id, Utc(2026, 11, 17, 9));
        Store.CompleteReview(review.Id, Utc(2026, 11, 17, 9, 1), ReviewOutcome.Good);
        var state = Store.GetReviewState(original.Id);
        var card = deck.Cards[0];
        var normalized = deck with
        {
            Cards = [card with
            {
                Question = DeckText.Escape(DeckText.Display(DeckMarkdown.Parse(card.Question)), slots: false),
                Answer = DeckText.Escape(DeckText.Display(DeckMarkdown.Parse(card.Answer)), slots: false)
            }]
        };
        Assert.AreEqual(DeckText.Display(DeckMarkdown.Parse(card.Question)),
            DeckText.Display(DeckMarkdown.Parse(normalized.Cards[0].Question)));
        Assert.AreEqual(new DeckImportChangeSummary(0, 1, 0), Store.PreviewDeckImport(Records(normalized)));
        Assert.AreEqual(new DeckImportChangeSummary(0, 1, 0), Store.ApplyDeckImport(Records(normalized)));
        Assert.AreEqual(original.Id, Store.GetCards(deck.Uid).Single().Id);
        Assert.AreEqual(state, Store.GetReviewState(original.Id));
        Assert.AreEqual(review.Id, Store.GetReviewEvents(deck.Uid).Single().Id);
        Assert.AreEqual(new DeckImportChangeSummary(0, 0, 0), Store.PreviewDeckImport(Records(normalized)));
    }

    [TestMethod]
    public void ApplyDeckImport_StringUidsIgnoreCaseWithoutMergingNumericStringsOrHistory()
    {
        PackageImportRecords Records(string uid, string question = "Initial")
        {
            var source = System.Text.Encoding.UTF8.GetBytes($$"""
                schemaVersion: 2
                uid: "{{uid}}"
                title: Deck
                cards:
                  - uid: "1"
                    question: "{{question}}"
                    answer: A
                  - uid: "01"
                    question: Second
                    answer: A
                """);
            var deck = new DeckV2Parser().Parse(source, TestDirectory);
            return ImportedPackage.FromDeckV2(deck).CreateRecords(deck.Title, Utc(2026, 11, 16, 8));
        }

        Store.ApplyDeckImport(Records("deck-a"));
        var original = Store.GetCards("deck-a").Single(card => card.Uid == "1");
        var second = Store.GetCards("DECK-A").Single(card => card.Uid == "01");
        Assert.AreNotEqual(original.Id, second.Id);
        var review = Store.StartReview(original.Id, Utc(2026, 11, 16, 9));
        Store.CompleteReview(review.Id, Utc(2026, 11, 16, 9, 1), ReviewOutcome.Good);
        var state = Store.GetReviewState(original.Id);
        Assert.AreEqual(new DeckImportChangeSummary(0, 0, 0), Store.PreviewDeckImport(Records("DECK-A")));

        Assert.AreEqual(new DeckImportChangeSummary(0, 1, 0),
            Store.ApplyDeckImport(Records("dEcK-a", "Updated")));
        var updated = Store.GetCards("deck-a").Single(card => card.Uid == "1");
        Assert.AreEqual(original.Id, updated.Id);
        Assert.AreEqual("Updated", updated.Question);
        Assert.AreEqual(state, Store.GetReviewState(updated.Id));
        Assert.AreEqual(review.Id, Store.GetReviewEvents("deck-a").Single().Id);
        Assert.AreEqual(second.Id, Store.GetCards("DECK-A").Single(card => card.Uid == "01").Id);

        Store.ApplyDeckImport(Records("1"));
        Store.ApplyDeckImport(Records("01"));
        Assert.HasCount(3, Store.GetPackages());
        Assert.AreNotEqual(Store.GetCards("1")[0].Id, Store.GetCards("01")[0].Id);
        Assert.IsNotNull(Store.CreateCard("deck-a", new CardContent("Local", "A", null, null, []),
            Utc(2026, 11, 16, 10)));
    }

    [TestMethod]
    public void ApplyDeckImport_PersistsControlsOnlyAndImageOnlyCardsWithoutInventingText()
    {
        var deck = new DeckV2(Guid.NewGuid().ToString("D"), "Composed", null,
        [
            new DeckCardV2(Guid.NewGuid().ToString("D"), null, null, null,
                [new DeckCheckboxV2("CHECK", "Check", true)], []),
            new DeckCardV2(Guid.NewGuid().ToString("D"), null, null, null,
                [new DeckImageV2("QUESTION", DeckSection.Question, "q.png", null, CardImageTestData.Png),
                 new DeckImageV2("ANSWER", DeckSection.Answer, "a.png", null, CardImageTestData.Png)], [])
        ]);
        var records = ImportedPackage.FromDeckV2(deck).CreateRecords(deck.Title, Utc(2026, 11, 16, 8));

        Store.ApplyDeckImport(records);

        var stored = Store.GetCards(deck.Uid);
        Assert.HasCount(2, stored);
        Assert.IsTrue(stored.All(card => card.Question == string.Empty && card.Answer == string.Empty));
        Assert.IsInstanceOfType<DeckCheckboxV2>(stored[0].DeckContent!.Elements[0]);
        Assert.AreEqual(DeckSection.Answer, stored[1].DeckContent!.Elements[1].Section);
    }

    [TestMethod]
    public void ApplyDeckImport_ReplacingWithALargerDeckDoesNotCollideWithArchivedPositions()
    {
        var deckUid = Guid.NewGuid().ToString("D");
        DeckCardV2 Card(string question) => new(Guid.NewGuid().ToString("D"), null, question, "A", [], []);
        PackageImportRecords Records(params DeckCardV2[] cards) =>
            ImportedPackage.FromDeckV2(new DeckV2(deckUid, "Deck", null, cards))
                .CreateRecords("Deck", Utc(2026, 11, 16, 8));
        var initial = Records(Card("Archived"));
        Store.ApplyDeckImport(initial);
        var archivedId = Store.GetCards(deckUid).Single().Id;
        var incoming = Records(Card("First"), Card("Second"), Card("Third"));

        Store.ApplyDeckImport(incoming);

        CollectionAssert.AreEqual(new[] { "First", "Second", "Third" },
            Store.GetCards(deckUid).Select(card => card.Question).ToArray());
        Assert.AreEqual(0, QueryInt32("SELECT is_active FROM cards WHERE id = $id;", ("$id", archivedId)));
        Assert.IsNotNull(Store.GetReviewState(archivedId));
        Store.ApplyDeckImport(initial);
        Assert.AreEqual(archivedId, Store.GetCards(deckUid).Single().Id);
    }

    [TestMethod]
    public void ApplyDeckImport_UpsertsWithinDeckAndPreservesArchivedHistory()
    {
        const string deckUid = "00000000-0000-1000-8000-000000000001";
        const string otherDeckUid = "00000000-0000-1000-8000-000000000002";
        const string retainedUid = "00000000-0000-1000-8000-000000000003";
        const string removedUid = "00000000-0000-1000-8000-000000000004";
        const string addedUid = "00000000-0000-1000-8000-000000000005";
        var importedAt = Utc(2026, 11, 12, 8);

        PackageImportRecords Records(string uid, string title, params DeckCardV2[] cards)
        {
            var deck = new DeckV2(uid, title, "fr", cards);
            return ImportedPackage.FromDeckV2(deck).CreateRecords(title, importedAt);
        }

        DeckCardV2 Card(string uid, string question, string answer) =>
            new(uid, null, question, answer, [], []);

        var originalDeck = Records(
            deckUid,
            "Deck v2",
            Card(retainedUid, "Question initiale", "Réponse initiale"),
            Card(removedUid, "Question retirée", "Réponse retirée"));
        Store.CreatePackage(originalDeck.Package, originalDeck.Cards, importedAt);
        var retainedOriginal = Store.GetCards(deckUid).Single(card => card.Uid == retainedUid);
        var removedOriginal = Store.GetCards(deckUid).Single(card => card.Uid == removedUid);

        var retainedReview = Store.StartReview(retainedOriginal.Id, importedAt.AddHours(1));
        Store.CompleteReview(retainedReview.Id, importedAt.AddHours(1).AddMinutes(1), ReviewOutcome.Good);
        var removedReview = Store.StartReview(removedOriginal.Id, importedAt.AddHours(2));
        Store.CompleteReview(removedReview.Id, importedAt.AddHours(2).AddMinutes(1), ReviewOutcome.Hard);
        var retainedState = Store.GetReviewState(retainedOriginal.Id);
        var retainedHistory = Store.GetReviewEvents(deckUid)
            .Single(review => review.CardId == retainedOriginal.Id);

        var otherDeck = Records(
            otherDeckUid,
            "Autre deck",
            Card(retainedUid, "Même UID dans un autre deck", "Contenu indépendant"));
        Store.CreatePackage(otherDeck.Package, otherDeck.Cards, importedAt);
        var otherDeckCard = Store.GetCards(otherDeckUid).Single();

        var updatedDeck = Records(
            deckUid,
            "Deck v2 mis à jour",
            Card(retainedUid, "Question modifiée", "Réponse modifiée"),
            Card(addedUid, "Nouvelle question", "Nouvelle réponse"));
        var preview = Store.PreviewDeckImport(updatedDeck);

        Assert.AreEqual(new DeckImportChangeSummary(1, 1, 1), preview);
        Assert.HasCount(2, Store.GetCards(deckUid), "Preview must not change stored cards.");
        Assert.AreEqual("Question initiale", Store.GetCards(deckUid).Single(card => card.Uid == retainedUid).Question);

        var applied = Store.ApplyDeckImport(updatedDeck);

        Assert.AreEqual(preview, applied);
        var activeCards = Store.GetCards(deckUid);
        Assert.HasCount(2, activeCards);
        var retainedUpdated = activeCards.Single(card => card.Uid == retainedUid);
        Assert.AreEqual(retainedOriginal.Id, retainedUpdated.Id);
        Assert.AreEqual("Question modifiée", retainedUpdated.Question);
        Assert.AreEqual("Réponse modifiée", retainedUpdated.Answer);
        Assert.AreEqual(retainedState, Store.GetReviewState(retainedOriginal.Id));
        Assert.AreEqual(retainedHistory, Store.GetReviewEvents(deckUid)
            .Single(review => review.CardId == retainedOriginal.Id));
        Assert.AreEqual(0, QueryInt32(
            "SELECT is_active FROM cards WHERE id = $id;",
            ("$id", removedOriginal.Id)));
        Assert.IsNotNull(Store.GetReviewState(removedOriginal.Id));
        Assert.AreEqual(removedReview.Id, Store.GetReviewEvents(deckUid)
            .Single(review => review.CardId == removedOriginal.Id).Id);

        var restoredDeck = Records(
            deckUid,
            "Deck v2 restauré",
            Card(removedUid, "Question restaurée", "Réponse restaurée"));
        Assert.AreEqual(
            new DeckImportChangeSummary(1, 0, 2),
            Store.PreviewDeckImport(restoredDeck));
        Store.ApplyDeckImport(restoredDeck);

        var restoredCard = Store.GetCards(deckUid).Single();
        Assert.AreEqual(removedOriginal.Id, restoredCard.Id);
        Assert.AreEqual("Question restaurée", restoredCard.Question);
        Assert.IsNotNull(Store.GetReviewState(removedOriginal.Id));
        Assert.AreEqual(removedReview.Id, Store.GetReviewEvents(deckUid)
            .Single(review => review.CardId == removedOriginal.Id).Id);
        var otherDeckAfterImport = Store.GetCards(otherDeckUid).Single();
        Assert.AreEqual(otherDeckCard.Id, otherDeckAfterImport.Id);
        Assert.AreEqual(otherDeckCard.Question, otherDeckAfterImport.Question);
        Assert.AreEqual(otherDeckCard.Answer, otherDeckAfterImport.Answer);
    }
}
