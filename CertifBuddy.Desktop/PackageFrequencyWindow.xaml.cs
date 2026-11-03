using System.Globalization;
using System.ComponentModel;
using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

/// <summary>Edits the percentage distribution of the selected review packages.</summary>
public partial class PackageFrequencyWindow : Window
{
    private readonly FrequencyRow[] _rows;

    /// <summary>Creates an editor initialized with the saved or an even distribution.</summary>
    /// <param name="packages">The selected packages.</param>
    /// <param name="percentages">Saved percentages, or null for an even initial distribution.</param>
    public PackageFrequencyWindow(
        IReadOnlyList<PackageRecord> packages,
        IReadOnlyDictionary<string, int>? percentages)
    {
        ArgumentNullException.ThrowIfNull(packages);
        var ids = packages.Select(package => package.Id).ToArray();
        percentages ??= PackageReviewFrequency.CreateEqual(ids);
        PackageReviewFrequency.Validate(ids, percentages);
        _rows = packages.Select(package => new FrequencyRow(
            package.Id, package.Name, percentages[package.Id], 101 - packages.Count, ChangePercentage)).ToArray();
        InitializeComponent();
        FrequencyRows.ItemsSource = _rows;
    }

    /// <summary>Gets the validated distribution after saving.</summary>
    public IReadOnlyDictionary<string, int>? Percentages { get; private set; }

    private void ChangePercentage(FrequencyRow changedRow, int value)
    {
        var remainder = value - changedRow.Value;
        changedRow.SetValue(value);
        foreach (var row in _rows)
        {
            if (ReferenceEquals(row, changedRow))
            {
                continue;
            }

            var adjustment = Math.Clamp(remainder, row.Value - row.Maximum, row.Value - 1);
            row.SetValue(row.Value - adjustment);
            remainder -= adjustment;
            if (remainder == 0)
            {
                break;
            }
        }

        ValidationMessage.Visibility = _rows.All(row => row.IsValid)
            ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var percentages = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in _rows)
        {
            if (!int.TryParse(row.Percentage, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                || value < 1 || value > row.Maximum)
            {
                ValidationMessage.Visibility = Visibility.Visible;
                return;
            }

            percentages.Add(row.Id, value);
        }

        if (percentages.Values.Sum() != 100)
        {
            ValidationMessage.Visibility = Visibility.Visible;
            return;
        }

        Percentages = percentages;
        DialogResult = true;
    }

    /// <summary>A package and its editable percentage text.</summary>
    public sealed class FrequencyRow : INotifyPropertyChanged
    {
        private readonly Action<FrequencyRow, int> _changePercentage;
        private string _percentage;
        private int _value;

        /// <summary>Creates an editable percentage row.</summary>
        /// <param name="id">The package identifier.</param>
        /// <param name="name">The package display name.</param>
        /// <param name="percentage">The initial percentage.</param>
        /// <param name="maximum">The largest percentage leaving at least one percent for other packages.</param>
        /// <param name="changePercentage">Updates this row and balances the other rows.</param>
        public FrequencyRow(string id, string name, int percentage, int maximum,
            Action<FrequencyRow, int> changePercentage)
        {
            Id = id;
            Name = name;
            _value = percentage;
            _percentage = percentage.ToString(CultureInfo.InvariantCulture);
            Maximum = maximum;
            _changePercentage = changePercentage;
        }

        /// <summary>Gets the package identifier.</summary>
        public string Id { get; }
        /// <summary>Gets the package name.</summary>
        public string Name { get; }
        /// <summary>Gets or sets the percentage being edited.</summary>
        public string Percentage
        {
            get => _percentage;
            set
            {
                if (_percentage == value)
                {
                    return;
                }

                _percentage = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Percentage)));
                if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var percentage)
                    && percentage >= 1 && percentage <= Maximum)
                {
                    _changePercentage(this, percentage);
                }
            }
        }

        /// <summary>Gets or sets the slider's current whole percentage.</summary>
        public int Value
        {
            get => _value;
            set => _changePercentage(this, Math.Clamp(value, 1, Maximum));
        }

        /// <summary>Gets the largest possible percentage for this selection.</summary>
        public int Maximum { get; }

        internal bool IsValid => int.TryParse(Percentage, NumberStyles.None,
            CultureInfo.InvariantCulture, out var value) && value == Value;

        internal void SetValue(int value)
        {
            _value = value;
            _percentage = value.ToString(CultureInfo.InvariantCulture);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Percentage)));
        }

        /// <summary>Notifies the numeric field and slider when a percentage changes.</summary>
        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
