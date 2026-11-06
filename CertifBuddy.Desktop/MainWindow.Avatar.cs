using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private readonly Dictionary<string, LoadedAvatarPreset> _avatarPresets = new(StringComparer.Ordinal);
    private string? _avatarLoadError;
    private string _activeAvatarPresetId = AvatarStoryboard.OwlPresetId;
    private string _pendingAvatarPresetId = AvatarStoryboard.OwlPresetId;
    private bool _isRefreshingAvatarSelection;
    private bool _isRefreshingAvatarSize = true;
    private bool _isCommittingSizeText;
    private int _avatarSizePercent = 100;
    private int _bubbleSizePercent = 100;
    private ReviewPromptWindow? _bubblePreviewWindow;

    private void InitializeAvatarSizes(AppSettings settings)
    {
        _avatarSizePercent = settings.AvatarSizePercent;
        _bubbleSizePercent = settings.BubbleSizePercent;
        RefreshAvatarSizeSliders();
        RefreshAvatarSizeAccessibility();
        RefreshBubblePreviewControls();
        _companionWindow.SetSizePercent(_avatarSizePercent);
    }

    private void RefreshAvatarSizeSliders()
    {
        _isRefreshingAvatarSize = true;
        try
        {
            AvatarSizeSlider.Value = _avatarSizePercent;
            BubbleSizeSlider.Value = _bubbleSizePercent;
            AvatarSizeTextBox.Text = _avatarSizePercent.ToString(CultureInfo.InvariantCulture);
            BubbleSizeTextBox.Text = _bubbleSizePercent.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _isRefreshingAvatarSize = false;
        }
    }

    private void RefreshAvatarSizeAccessibility()
    {
        foreach (var row in GetSizeRows())
        {
            AutomationProperties.SetName(
                row.TextBox,
                UiText.Format("SizeValueFieldName", _uiLanguage, Text(row.LabelKey)));
        }
    }

    private void AvatarSize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isRefreshingAvatarSize)
        {
            return;
        }

        if (sender is Slider slider)
        {
            var row = GetSizeRows().Single(candidate => ReferenceEquals(candidate.Slider, slider));
            row.TextBox.Text = ((int)Math.Round(slider.Value)).ToString(CultureInfo.InvariantCulture);
            if (!_isCommittingSizeText)
            {
                HideSizeValidation(row);
            }
        }

        try
        {
            var avatarSize = (int)Math.Round(AvatarSizeSlider.Value);
            var bubbleSize = (int)Math.Round(BubbleSizeSlider.Value);
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with
            {
                AvatarSizePercent = avatarSize,
                BubbleSizePercent = bubbleSize
            });
            _avatarSizePercent = avatarSize;
            _bubbleSizePercent = bubbleSize;
            _companionWindow.SetSizePercent(avatarSize);
            _activePromptWindow?.SetSizePercent(bubbleSize);
            _bubblePreviewWindow?.SetSizePercent(bubbleSize);
        }
        catch (LocalStorageException exception)
        {
            RefreshAvatarSizeSliders();
            ShowSettingsStorageError(exception);
        }
    }

    private void SizeTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e) =>
        e.Handled = !e.Text.All(char.IsAsciiDigit);

    private void SizeTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(DataFormats.UnicodeText) is not string text
            || !text.Trim().All(char.IsAsciiDigit))
        {
            e.CancelCommand();
        }
    }

    private void SizeTextBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            textBox.SelectAll();
        }
    }

    private void SizeTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox)
        {
            return;
        }

        var row = GetSizeRow(textBox);
        switch (e.Key)
        {
            case Key.Enter:
                CommitSizeText(row);
                textBox.SelectAll();
                e.Handled = true;
                break;
            case Key.Escape:
                textBox.Text = ((int)Math.Round(row.Slider.Value)).ToString(CultureInfo.InvariantCulture);
                HideSizeValidation(row);
                textBox.SelectAll();
                e.Handled = true;
                break;
            case Key.Up or Key.Down:
                CommitSizeText(row);
                row.Slider.Value = Math.Clamp(
                    row.Slider.Value + (e.Key == Key.Up ? 1 : -1),
                    row.Slider.Minimum,
                    row.Slider.Maximum);
                textBox.SelectAll();
                e.Handled = true;
                break;
        }
    }

    private void SizeTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            CommitSizeText(GetSizeRow(textBox));
        }
    }

    /// <summary>
    /// Applies the typed percentage: out-of-range numbers are clamped with an explanation,
    /// anything else restores the current value.
    /// </summary>
    private void CommitSizeText(SizeRow row)
    {
        var current = (int)Math.Round(row.Slider.Value);
        if (!int.TryParse(row.TextBox.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var typed))
        {
            row.TextBox.Text = current.ToString(CultureInfo.InvariantCulture);
            ShowSizeValidation(row, Text("SizeInvalidNumber"));
            return;
        }

        var value = Math.Clamp(typed, AppSettings.MinimumDisplaySizePercent, AppSettings.MaximumDisplaySizePercent);
        if (value != typed)
        {
            ShowSizeValidation(row, UiText.Format("SizeAdjusted", _uiLanguage, value));
        }
        else
        {
            HideSizeValidation(row);
        }

        row.TextBox.Text = value.ToString(CultureInfo.InvariantCulture);
        _isCommittingSizeText = true;
        try
        {
            row.Slider.Value = value;
        }
        finally
        {
            _isCommittingSizeText = false;
        }
    }

    private static void ShowSizeValidation(SizeRow row, string message)
    {
        row.ValidationText.Text = message;
        row.ValidationText.Visibility = Visibility.Visible;
    }

    private static void HideSizeValidation(SizeRow row)
    {
        row.ValidationText.Text = string.Empty;
        row.ValidationText.Visibility = Visibility.Collapsed;
    }

    private void BubblePreview_Click(object sender, RoutedEventArgs e)
    {
        if (_bubblePreviewWindow is not null)
        {
            CloseBubblePreview();
            return;
        }

        if (_activePromptWindow is not null)
        {
            return;
        }

        var preview = ReviewPromptWindow.CreatePreview(_localStore);
        preview.SetSizePercent(_bubbleSizePercent);
        preview.Closed += (_, _) =>
        {
            if (ReferenceEquals(_bubblePreviewWindow, preview))
            {
                _bubblePreviewWindow = null;
                RefreshBubblePreviewControls();
            }
        };
        _bubblePreviewWindow = preview;
        preview.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
        preview.Show();
        RefreshBubblePreviewControls();
    }

    private void CloseBubblePreview()
    {
        var preview = _bubblePreviewWindow;
        _bubblePreviewWindow = null;
        preview?.CloseIfOpen();
        RefreshBubblePreviewControls();
    }

    private void RefreshBubblePreviewControls()
    {
        var isQuestionDisplayed = _activePromptWindow is not null;
        BubblePreviewButton.IsEnabled = !isQuestionDisplayed;
        BubblePreviewButton.SetResourceReference(
            ContentProperty,
            _bubblePreviewWindow is null ? "BubblePreviewShow" : "BubblePreviewHide");
        BubblePreviewButton.SetResourceReference(
            ToolTipProperty,
            isQuestionDisplayed ? "BubblePreviewUnavailable" : "BubblePreviewHint");
    }

    private SizeRow GetSizeRow(TextBox textBox) =>
        GetSizeRows().Single(row => ReferenceEquals(row.TextBox, textBox));

    private SizeRow[] GetSizeRows() =>
    [
        new(AvatarSizeSlider, AvatarSizeTextBox, AvatarSizeValidationText, "AvatarSizeLabel"),
        new(BubbleSizeSlider, BubbleSizeTextBox, BubbleSizeValidationText, "BubbleSizeLabel")
    ];

    private sealed record SizeRow(Slider Slider, TextBox TextBox, TextBlock ValidationText, string LabelKey);

    private void AvatarPreset_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingAvatarSelection
            || sender is not RadioButton { Tag: string presetId }
            || !_avatarPresets.ContainsKey(presetId))
        {
            return;
        }

        _pendingAvatarPresetId = presetId;
        AvatarSelectionStatus.Text = UiText.Format(
            "AvatarSelectionPending",
            _uiLanguage,
            Text(GetAvatarNameKey(presetId)));
        RefreshAvatarPresetSelectionState();
    }

    private void CancelAvatarPreset_Click(object sender, RoutedEventArgs e)
    {
        _pendingAvatarPresetId = _activeAvatarPresetId;
        RefreshAvatarSelectionStatus();
        RefreshAvatarPresetSelectionState();
    }

    private void ApplyAvatarPreset_Click(object sender, RoutedEventArgs e)
    {
        if (_pendingAvatarPresetId == _activeAvatarPresetId
            || !_avatarPresets.TryGetValue(_pendingAvatarPresetId, out var preset))
        {
            return;
        }

        try
        {
            _ = preset.GetSequence(_companionWindow.CharacterControl.AnimationId);
            var icon = AvatarWindowIcon.Create(preset);
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { AvatarPresetId = _pendingAvatarPresetId });
            _companionWindow.CharacterControl.Preset = preset;
            AvatarWindowIcon.Apply(icon);
            _activeAvatarPresetId = _pendingAvatarPresetId;
            _avatarLoadError = null;
            UiResources.SetAvatarPreset(_activeAvatarPresetId);
            RefreshTrayMenu();
            AvatarSelectionStatus.Text = UiText.Format(
                "AvatarSelectionApplied",
                _uiLanguage,
                Text(GetAvatarNameKey(_activeAvatarPresetId)));
            RefreshAvatarPresetSelectionState();
        }
        catch (LocalStorageException exception)
        {
            AvatarSelectionStatus.Text = Text("AvatarSelectionSaveFailed");
            ShowSettingsStorageError(exception);
        }
        catch (AvatarAssetException exception)
        {
            AvatarSelectionStatus.Text = UiText.Format(
                "AvatarSelectionLoadFailure",
                _uiLanguage,
                exception.Message);
        }
    }

    private void InitializeAvatarPresetOptions()
    {
        _isRefreshingAvatarSelection = true;
        try
        {
            foreach (var option in GetAvatarOptions())
            {
                option.RadioButton.IsChecked = option.PresetId == _pendingAvatarPresetId;
                option.CurrentIndicator.Visibility = option.PresetId == _activeAvatarPresetId
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                try
                {
                    option.Preview.Preset = LoadAvatarPreset(option.PresetId);
                }
                catch (AvatarAssetException exception)
                {
                    option.RadioButton.IsEnabled = false;
                    option.ErrorText.Text = UiText.Format(
                        "AvatarPreviewFailure",
                        _uiLanguage,
                        exception.Message);
                    option.ErrorText.Visibility = Visibility.Visible;
                }
            }
        }
        finally
        {
            _isRefreshingAvatarSelection = false;
        }

        RefreshAvatarSelectionStatus();
        RefreshAvatarPresetSelectionState();
    }

    private void RefreshAvatarSelectionStatus()
    {
        if (_avatarLoadError is not null
            || !AvatarStoryboard.PresetIds.Contains(_activeAvatarPresetId, StringComparer.Ordinal))
        {
            AvatarSelectionStatus.Text = Text("AvatarCurrentSelectionUnavailable");
        }
        else if (_pendingAvatarPresetId != _activeAvatarPresetId)
        {
            AvatarSelectionStatus.Text = UiText.Format(
                "AvatarSelectionPending",
                _uiLanguage,
                Text(GetAvatarNameKey(_pendingAvatarPresetId)));
        }
        else
        {
            AvatarSelectionStatus.Text = UiText.Format(
                "AvatarCurrentSelection",
                _uiLanguage,
                Text(GetAvatarNameKey(_activeAvatarPresetId)));
        }
    }

    private void RefreshAvatarPresetSelectionState()
    {
        var hasPendingSelection = _pendingAvatarPresetId != _activeAvatarPresetId
            && _avatarPresets.ContainsKey(_pendingAvatarPresetId);
        ApplyAvatarPresetButton.IsEnabled = hasPendingSelection;
        CancelAvatarPresetButton.IsEnabled = hasPendingSelection;
        foreach (var option in GetAvatarOptions())
        {
            option.CurrentIndicator.Visibility = option.PresetId == _activeAvatarPresetId
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private LoadedAvatarPreset LoadAvatarPreset(string presetId)
    {
        if (_avatarPresets.TryGetValue(presetId, out var preset))
        {
            return preset;
        }

        preset = AvatarPresetLoader.Load(presetId);
        _avatarPresets.Add(presetId, preset);
        return preset;
    }

    private string? LoadCompanionAvatar(string presetId)
    {
        try
        {
            var preset = LoadAvatarPreset(presetId);
            var icon = AvatarWindowIcon.Create(preset);
            _companionWindow.CharacterControl.Preset = preset;
            AvatarWindowIcon.Apply(icon);
            return null;
        }
        catch (AvatarAssetException exception)
        {
            _companionWindow.CharacterControl.ShowLoadError(exception.Message);
            return exception.Message;
        }
    }

    private string GetAvatarNameKey(string presetId) => presetId switch
    {
        AvatarStoryboard.OwlPresetId => "AvatarOwlName",
        AvatarStoryboard.FoxPresetId => "AvatarFoxName",
        AvatarStoryboard.AxolotlPresetId => "AvatarAxolotlName",
        AvatarStoryboard.SunPresetId => "AvatarSunName",
        AvatarStoryboard.CatPresetId => "AvatarCatName",
        AvatarStoryboard.DogPresetId => "AvatarDogName",
        AvatarStoryboard.PandaPresetId => "AvatarPandaName",
        AvatarStoryboard.GibbonPresetId => "AvatarGibbonName",
        _ => throw new ArgumentOutOfRangeException(nameof(presetId), presetId, null)
    };

    private (
        string PresetId,
        RadioButton RadioButton,
        PixelArtCharacterControl Preview,
        TextBlock CurrentIndicator,
        TextBlock ErrorText)[] GetAvatarOptions() =>
    [
        (AvatarStoryboard.OwlPresetId, AvatarOwlOption, AvatarOwlPreview, AvatarOwlCurrentIndicator, AvatarOwlErrorText),
        (AvatarStoryboard.FoxPresetId, AvatarFoxOption, AvatarFoxPreview, AvatarFoxCurrentIndicator, AvatarFoxErrorText),
        (AvatarStoryboard.AxolotlPresetId, AvatarAxolotlOption, AvatarAxolotlPreview, AvatarAxolotlCurrentIndicator, AvatarAxolotlErrorText),
        (AvatarStoryboard.SunPresetId, AvatarSunOption, AvatarSunPreview, AvatarSunCurrentIndicator, AvatarSunErrorText),
        (AvatarStoryboard.CatPresetId, AvatarCatOption, AvatarCatPreview, AvatarCatCurrentIndicator, AvatarCatErrorText),
        (AvatarStoryboard.DogPresetId, AvatarDogOption, AvatarDogPreview, AvatarDogCurrentIndicator, AvatarDogErrorText),
        (AvatarStoryboard.PandaPresetId, AvatarPandaOption, AvatarPandaPreview, AvatarPandaCurrentIndicator, AvatarPandaErrorText),
        (AvatarStoryboard.GibbonPresetId, AvatarGibbonOption, AvatarGibbonPreview, AvatarGibbonCurrentIndicator, AvatarGibbonErrorText)
    ];
}
