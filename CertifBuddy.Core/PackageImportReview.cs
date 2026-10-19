using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CertifBuddy.Core;

public sealed class ReviewedImportCard : INotifyPropertyChanged
{
    private string _question;
    private string _answer;
    private bool _isExcluded;

    internal ReviewedImportCard(int index, ImportedCard card)
    {
        Index = index;
        OriginalCard = card;
        _question = card.Question;
        _answer = card.Answer;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public int Index { get; }

    public string DisplayLabel => $"Carte {Index + 1}";

    public ImportedCard OriginalCard { get; }

    public string Question
    {
        get => _question;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_question == value)
            {
                return;
            }

            _question = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(QuestionDiagnostic));
            OnPropertyChanged(nameof(Diagnostic));
            OnPropertyChanged(nameof(IsValid));
            OnPropertyChanged(nameof(IsCorrected));
            OnPropertyChanged(nameof(Status));
        }
    }

    public string Answer
    {
        get => _answer;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_answer == value)
            {
                return;
            }

            _answer = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AnswerDiagnostic));
            OnPropertyChanged(nameof(Diagnostic));
            OnPropertyChanged(nameof(IsValid));
            OnPropertyChanged(nameof(IsCorrected));
            OnPropertyChanged(nameof(Status));
        }
    }

    public bool IsExcluded
    {
        get => _isExcluded;
        set
        {
            if (_isExcluded == value)
            {
                return;
            }

            _isExcluded = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Status));
        }
    }

    public string QuestionDiagnostic =>
        string.IsNullOrWhiteSpace(Question)
            ? $"$.cards[{Index}].question : la question ne peut pas être vide ou blanche."
            : string.Empty;

    public string AnswerDiagnostic =>
        string.IsNullOrWhiteSpace(Answer)
            ? $"$.cards[{Index}].answer : la réponse ne peut pas être vide ou blanche."
            : string.Empty;

    public string Diagnostic => string.Join(
        Environment.NewLine,
        new[] { QuestionDiagnostic, AnswerDiagnostic }
            .Where(diagnostic => diagnostic.Length > 0));

    public bool IsValid =>
        QuestionDiagnostic.Length == 0 && AnswerDiagnostic.Length == 0;

    public bool IsCorrected =>
        IsValid
        && (Question != OriginalCard.Question || Answer != OriginalCard.Answer);

    public string Status => IsExcluded
        ? "Exclue"
        : !IsValid
            ? "Invalide — corrigez la question et la réponse ou excluez cette carte."
            : IsCorrected
                ? "Corrigée"
                : "Valide";

    internal ImportedCard ToImportedCard() =>
        OriginalCard with { Question = Question, Answer = Answer };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class PackageImportReview : INotifyPropertyChanged
{
    private readonly IReadOnlyList<ReviewedImportCard> _cards;

    public PackageImportReview(ImportedPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        Title = package.Title;
        _cards = package.Cards
            .Select((card, index) => new ReviewedImportCard(index, card))
            .ToArray();

        foreach (var card in _cards)
        {
            card.PropertyChanged += OnCardPropertyChanged;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Title { get; }

    public IReadOnlyList<ReviewedImportCard> Cards => _cards;

    public int AcceptedCount => ValidCount + CorrectedCount;

    public int ValidCount =>
        _cards.Count(card => !card.IsExcluded && card.IsValid && !card.IsCorrected);

    public int CorrectedCount =>
        _cards.Count(card => !card.IsExcluded && card.IsCorrected);

    public int ExcludedCount => _cards.Count(card => card.IsExcluded);

    public int InvalidCount =>
        _cards.Count(card => !card.IsExcluded && !card.IsValid);

    public bool CanConfirm => AcceptedCount > 0 && InvalidCount == 0;

    public string Summary =>
        $"{AcceptedCount} acceptée{(AcceptedCount == 1 ? string.Empty : "s")} "
        + $"({ValidCount} valide{(ValidCount == 1 ? string.Empty : "s")}, "
        + $"{CorrectedCount} corrigée{(CorrectedCount == 1 ? string.Empty : "s")}), "
        + $"{ExcludedCount} exclue{(ExcludedCount == 1 ? string.Empty : "s")}, "
        + $"{InvalidCount} invalide{(InvalidCount == 1 ? string.Empty : "s")} "
        + $"sur {_cards.Count} carte{(_cards.Count == 1 ? string.Empty : "s")}.";

    public PackageImportRecords CreateRecords(string packageName, DateTimeOffset importedAt)
    {
        if (!CanConfirm)
        {
            throw new InvalidOperationException(
                "Corrigez ou excluez les cartes invalides et conservez au moins une carte avant de confirmer.");
        }

        var acceptedCards = _cards
            .Where(card => !card.IsExcluded)
            .Select(card => card.ToImportedCard())
            .ToArray();
        var package = new ImportedPackage(Title, acceptedCards);
        return package.CreateRecords(packageName, acceptedCards, importedAt);
    }

    private void OnCardPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        OnPropertyChanged(nameof(AcceptedCount));
        OnPropertyChanged(nameof(ValidCount));
        OnPropertyChanged(nameof(CorrectedCount));
        OnPropertyChanged(nameof(ExcludedCount));
        OnPropertyChanged(nameof(InvalidCount));
        OnPropertyChanged(nameof(CanConfirm));
        OnPropertyChanged(nameof(Summary));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
