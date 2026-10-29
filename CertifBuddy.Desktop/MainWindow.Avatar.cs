using System.Windows;
using System.Windows.Controls;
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
        ApplyAvatarPresetButton.IsEnabled = _pendingAvatarPresetId != _activeAvatarPresetId
            && _avatarPresets.ContainsKey(_pendingAvatarPresetId);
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
