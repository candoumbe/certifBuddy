namespace CertifBuddy.Domain.UserCollections;

public enum PersonalDeckStatus
{
    Draft,
    Confirmed
}

public sealed class PersonalDeck
{
    private readonly List<DeckCard> _cards;

    public PersonalDeck(
        Guid id,
        string ownerId,
        string title,
        PersonalDeckStatus status,
        IEnumerable<DeckCard> cards,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc)
    {
        Id = id;
        OwnerId = ownerId;
        Title = title;
        Status = status;
        _cards = cards.ToList();
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
    }

    public Guid Id { get; }

    public string OwnerId { get; }

    public string Title { get; }

    public PersonalDeckStatus Status { get; private set; }

    public IReadOnlyList<DeckCard> Cards => _cards;

    public DateTimeOffset CreatedAtUtc { get; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static PersonalDeck CreateDraft(
        string ownerId,
        string title,
        IEnumerable<DeckCard> cards,
        DateTimeOffset now) =>
        new(Guid.NewGuid(), ownerId, title, PersonalDeckStatus.Draft, cards, now, now);

    public DeckConfirmationResult Confirm(
        IReadOnlyCollection<Guid> approvedCardIds,
        IReadOnlyCollection<Guid> excludedCardIds,
        DateTimeOffset now)
    {
        if (Status != PersonalDeckStatus.Draft)
        {
            return DeckConfirmationResult.Failure("deck_not_draft");
        }

        if (approvedCardIds.Count != approvedCardIds.Distinct().Count()
            || excludedCardIds.Count != excludedCardIds.Distinct().Count()
            || approvedCardIds.Intersect(excludedCardIds).Any())
        {
            return DeckConfirmationResult.Failure("invalid_card_selection");
        }

        var cardIds = _cards.Select(card => card.Id).ToHashSet();
        if (approvedCardIds.Any(id => !cardIds.Contains(id))
            || excludedCardIds.Any(id => !cardIds.Contains(id)))
        {
            return DeckConfirmationResult.Failure("unknown_card");
        }

        var updatedCards = _cards
            .Select(card => card with
            {
                IsIncluded = !excludedCardIds.Contains(card.Id),
                IsApproved = approvedCardIds.Contains(card.Id)
            })
            .ToList();

        if (!updatedCards.Any(card => card.IsIncluded))
        {
            return DeckConfirmationResult.Failure("no_included_cards");
        }

        if (updatedCards.Any(card =>
                card.IsIncluded && (!card.IsApproved || !card.IsComplete)))
        {
            return DeckConfirmationResult.Failure("cards_require_approval");
        }

        _cards.Clear();
        _cards.AddRange(updatedCards);
        Status = PersonalDeckStatus.Confirmed;
        UpdatedAtUtc = now;
        return DeckConfirmationResult.Success();
    }
}

public sealed record DeckConfirmationResult(bool Succeeded, string? ErrorCode)
{
    public static DeckConfirmationResult Success() => new(true, null);

    public static DeckConfirmationResult Failure(string errorCode) => new(false, errorCode);
}
