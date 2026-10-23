using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow : Window
{
    private readonly AssistantSession _assistantSession;
    private readonly LocalStore _localStore;
    private readonly CompanionCharacterStateMachine _characterStateMachine = new();
    private readonly CompanionDisplayStateMachine _companionDisplayStateMachine = new();
    private readonly CompanionWindow _companionWindow;
    private readonly PackageImportFileReader _packageImportFileReader = new();
    private readonly DispatcherTimer _reviewTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _isRefreshingPackages;
    private bool _isRefreshingPreferences;
    private bool _isSystemLocked;
    private bool _isSystemSuspended;
    private bool _isClosed;
    private bool _isRefreshingStatisticsFilters;
    private ReviewPromptWindow? _activePromptWindow;
    private ReviewInvitationWindow? _reviewInvitationWindow;
    private string _uiLanguage;
    private string? _activePackageId;
    private MainPage _currentPage = MainPage.Home;
    private string? _lastReviewCardId;
    private readonly HashSet<string> _presentedCardIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, LoadedAvatarPreset> _avatarPresets = new(StringComparer.Ordinal);
    private string? _avatarLoadError;
    private string _activeAvatarPresetId = AvatarStoryboard.OwlPresetId;
    private string _pendingAvatarPresetId = AvatarStoryboard.OwlPresetId;
    private bool _isRefreshingAvatarSelection;
    private bool _companionWanderingEnabled;

    public MainWindow(AssistantSession assistantSession, LocalStore localStore)
    {
        _assistantSession = assistantSession ?? throw new ArgumentNullException(nameof(assistantSession));
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        var settings = _localStore.GetSettings();
        _activeAvatarPresetId = settings.AvatarPresetId;
        _pendingAvatarPresetId = settings.AvatarPresetId;
        _uiLanguage = settings.UiLanguage;
        _companionWanderingEnabled = settings.CompanionWanderingEnabled;
        UiResources.SetLanguage(_uiLanguage);
        InitializeComponent();
        InitializeStatisticsFilters();
        UpdateNavigation(_currentPage);
        _companionWindow = new CompanionWindow(
            settings.MonitorDeviceId,
            settings.PositionX,
            settings.PositionY);
        _companionWindow.IsWanderingEnabled = _companionWanderingEnabled;
        _companionDisplayStateMachine.SetPaused(!_assistantSession.IsActive);
        _companionWindow.PositionCommitted += CompanionWindow_PositionCommitted;
        _companionWindow.BoundsChanged += CompanionWindow_BoundsChanged;
        _companionWindow.ClickRequested += CompanionWindow_ClickRequested;
        _characterStateMachine.StateChanged += _companionWindow.SetCharacterState;
        _avatarLoadError = LoadCompanionAvatar(_activeAvatarPresetId);
        InitializeAvatarPresetOptions();
        _companionDisplayStateMachine.StateChanged += CompanionDisplayStateMachine_StateChanged;
        ContentRendered += MainWindow_ContentRendered;
        _reviewTimer.Tick += ReviewTimer_Tick;
        SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
        SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
        RefreshAssistantControls();
        RefreshAssistantPreferences();
        RefreshPackageList();
        _reviewTimer.Start();
    }

    private void StartAssistant_Click(object sender, RoutedEventArgs e)
    {
        UpdateAssistantState(isActive: true);
        if (_assistantSession.IsActive)
        {
            PresentNextReviewCard();
        }
    }

    private void PauseAssistant_Click(object sender, RoutedEventArgs e)
    {
        UpdateAssistantState(isActive: false);
    }

    private void PresentReview_Click(object sender, RoutedEventArgs e)
    {
        PresentNextReviewCard(manual: true);
    }

    private void CompanionVisibility_Click(object sender, RoutedEventArgs e)
    {
        if (_companionDisplayStateMachine.IsQuestionDisplayed)
        {
            return;
        }

        if (_companionDisplayStateMachine.IsHidden)
        {
            _companionDisplayStateMachine.Show();
        }
        else
        {
            _companionDisplayStateMachine.TryHide();
        }
    }

    private void CompanionWandering_Click(object sender, RoutedEventArgs e)
    {
        var enabled = !_companionWanderingEnabled;
        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { CompanionWanderingEnabled = enabled });
            _companionWanderingEnabled = enabled;
            _companionWindow.IsWanderingEnabled = enabled;
            RefreshCompanionWanderingButton();
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
        }
    }

    private void SaveInterval_Click(object sender, RoutedEventArgs e)
    {
        if (!ReviewSettingsInput.TryParse(
                QuestionsPerSeriesTextBox.Text,
                IntervalMinutesTextBox.Text,
                out var questionsPerSeries,
                out var intervalMinutes))
        {
            MessageBox.Show(
                Text("InvalidReviewSettingsMessage"),
                Text("InvalidIntervalTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            RefreshAssistantPreferences();
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with
            {
                IntervalSeconds = intervalMinutes * 60,
                QuestionsPerSeries = questionsPerSeries
            });
            _assistantSession.SetInterval(TimeSpan.FromMinutes(intervalMinutes));
            _assistantSession.SetQuestionsPerSeries(questionsPerSeries);
            RefreshAssistantControls();
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            RefreshAssistantPreferences();
        }
    }

    private void UiLanguageComboBox_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences
            || UiLanguageComboBox.SelectedValue is not string language
            || language is not ("fr" or "en"))
        {
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { UiLanguage = language });
            _uiLanguage = language;
            UiResources.SetLanguage(language);
            UpdateNavigation(_currentPage);
            RefreshAvatarSelectionStatus();
            RefreshAssistantControls();
            RefreshPackageList();
            if (_currentPage == MainPage.Statistics)
            {
                RefreshStatisticsTimeline();
            }
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            RefreshAssistantPreferences();
        }
    }

    private void Quit_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void NavigateHome_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Home);

    private void NavigatePackages_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Packages);

    private void NavigateStatistics_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Statistics);

    private void NavigateAvatar_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Avatar);

    private void NavigateTo(MainPage page)
    {
        _currentPage = page;
        UpdateNavigation(page);
        if (page == MainPage.Statistics)
        {
            RefreshStatisticsSummary();
            RefreshStatisticsTimeline();
        }
    }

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
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { AvatarPresetId = _pendingAvatarPresetId });
            _companionWindow.CharacterControl.Preset = preset;
            _activeAvatarPresetId = _pendingAvatarPresetId;
            _avatarLoadError = null;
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
            _companionWindow.CharacterControl.Preset = LoadAvatarPreset(presetId);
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
        (AvatarStoryboard.AxolotlPresetId, AvatarAxolotlOption, AvatarAxolotlPreview, AvatarAxolotlCurrentIndicator, AvatarAxolotlErrorText)
    ];

    private void InitializeStatisticsFilters()
    {
        var filter = ReviewTimelineFilter.ForLastThirtyDays(
            DateOnly.FromDateTime(DateTime.Now));
        _isRefreshingStatisticsFilters = true;
        try
        {
            StatisticsStartDatePicker.SelectedDate = filter.StartDate.ToDateTime(TimeOnly.MinValue);
            StatisticsEndDatePicker.SelectedDate = filter.EndDate.ToDateTime(TimeOnly.MinValue);
        }
        finally
        {
            _isRefreshingStatisticsFilters = false;
        }
    }

    private void StatisticsPackageComboBox_SelectionChanged(
        object sender,
        RoutedEventArgs e)
    {
        if (!_isRefreshingStatisticsFilters)
        {
            RefreshStatisticsSummary();
            RefreshStatisticsTimeline();
        }
    }

    private void StatisticsDatePicker_SelectedDateChanged(
        object? sender,
        RoutedEventArgs e)
    {
        if (!_isRefreshingStatisticsFilters)
        {
            RefreshStatisticsTimeline();
        }
    }

    private void ApplyStatisticsFilters_Click(object sender, RoutedEventArgs e) =>
        RefreshStatisticsTimeline();

    private void UpdateNavigation(MainPage page)
    {
        var navigationItems = new[]
        {
            (
                Page: MainPage.Home,
                Button: NavigationHomeButton,
                Indicator: NavigationHomeActiveIndicator,
                LabelKey: "NavigationHome"),
            (
                Page: MainPage.Packages,
                Button: NavigationPackagesButton,
                Indicator: NavigationPackagesActiveIndicator,
                LabelKey: "NavigationPackages"),
            (
                Page: MainPage.Statistics,
                Button: NavigationStatisticsButton,
                Indicator: NavigationStatisticsActiveIndicator,
                LabelKey: "NavigationStatistics"),
            (
                Page: MainPage.Avatar,
                Button: NavigationAvatarButton,
                Indicator: NavigationAvatarActiveIndicator,
                LabelKey: "NavigationAvatar")
        };

        foreach (var item in navigationItems)
        {
            var isActive = item.Page == page;
            var label = Text(item.LabelKey);
            var accessKeyMarkerIndex = label.IndexOf('_');
            if (accessKeyMarkerIndex < 0 || accessKeyMarkerIndex == label.Length - 1)
            {
                throw new InvalidOperationException(
                    $"Navigation label '{item.LabelKey}' must define an access key.");
            }

            item.Button.Style = (Style)FindResource(
                isActive ? "ActiveNavigationButtonStyle" : "NavigationButtonStyle");
            item.Indicator.Visibility = isActive ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(
                item.Button,
                label.Replace("_", string.Empty, StringComparison.Ordinal));
            AutomationProperties.SetAcceleratorKey(
                item.Button,
                $"Alt+{char.ToUpperInvariant(label[accessKeyMarkerIndex + 1])}");
            AutomationProperties.SetItemStatus(
                item.Button,
                isActive ? Text("NavigationCurrentPageStatus") : string.Empty);
        }

        var (titleKey, descriptionKey) = page switch
        {
            MainPage.Home => ("PageHomeTitle", "HomeSubtitle"),
            MainPage.Packages => ("PagePackagesTitle", "PagePackagesDescription"),
            MainPage.Statistics => ("PageStatisticsTitle", "PageStatisticsDescription"),
            MainPage.Avatar => ("PageAvatarTitle", "PageAvatarDescription"),
            _ => throw new ArgumentOutOfRangeException(nameof(page))
        };

        CurrentPageTitle.Text = Text(titleKey);
        CurrentPageDescription.Text = Text(descriptionKey);
        CurrentPageDescription.Visibility = page == MainPage.Home
            ? Visibility.Visible
            : Visibility.Collapsed;
        HomePageContent.Visibility = page == MainPage.Home
            ? Visibility.Visible
            : Visibility.Collapsed;
        PackagesPageContent.Visibility = page == MainPage.Packages
            ? Visibility.Visible
            : Visibility.Collapsed;
        StatisticsPageContent.Visibility = page == MainPage.Statistics
            ? Visibility.Visible
            : Visibility.Collapsed;
        AvatarPageContent.Visibility = page == MainPage.Avatar
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _isClosed = true;
        _reviewTimer.Stop();
        SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
        SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
        _assistantSession.Close();
        _presentedCardIds.Clear();
        _activePromptWindow?.CloseIfOpen();
        DismissScheduledReviewInvitation();
        _companionWindow.CloseForShutdown();
    }

    private void MainWindow_ContentRendered(object? sender, EventArgs e)
    {
        ContentRendered -= MainWindow_ContentRendered;
        if (!_isClosed)
        {
            _companionWindow.SetCompanionVisible(!_companionDisplayStateMachine.IsHidden);
        }

        if (_avatarLoadError is { } diagnostic)
        {
            MessageBox.Show(
                this,
                $"{Text("AvatarLoadFailure")}{Environment.NewLine}{UiText.Format("StorageDiagnostic", _uiLanguage, diagnostic)}",
                Text("ApplicationTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>
    private void CompanionDisplayStateMachine_StateChanged(CompanionDisplayState state)
    {
        _companionWindow.IsInvitationDisplayed = _companionDisplayStateMachine.IsInvitationDisplayed;
        _companionWindow.SetCompanionVisible(!_companionDisplayStateMachine.IsHidden);
        if (state == CompanionDisplayState.Invitation)
        {
            ShowReviewInvitationWindow();
        }
        else
        {
            CloseReviewInvitationWindow();
        }

        RefreshCompanionVisibilityButton();
    }

    private void CompanionWindow_PositionCommitted(string monitorDeviceId, NormalizedPosition position)
    {
        try
        {
            _localStore.SaveCompanionPosition(monitorDeviceId, position);
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
        }
    }

    private void CompanionWindow_BoundsChanged()
    {
        _activePromptWindow?.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
        _reviewInvitationWindow?.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
    }

    private void CompanionWindow_ClickRequested()
    {
        if (_companionDisplayStateMachine.State is CompanionDisplayState.Invitation
            or CompanionDisplayState.Question)
        {
            return;
        }

        PresentNextReviewCard(manual: true);
    }

    private void ImportPackage_Click(object sender, RoutedEventArgs e)
    {
        var fileDialog = new OpenFileDialog
        {
            Title = Text("SelectImportFileTitle"),
            Filter = Text("ImportFileFilter"),
            DefaultExt = ".json",
            CheckFileExists = true,
            Multiselect = false
        };

        if (fileDialog.ShowDialog(this) != true)
        {
            return;
        }

        ImportedPackage package;
        try
        {
            package = _packageImportFileReader.Read(fileDialog.FileName, _uiLanguage);
        }
        catch (PackageImportException exception)
        {
            MessageBox.Show(
                UiText.TranslateImportError(exception.Message, _uiLanguage),
                Text("ImportFailedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        var previewWindow = new ImportPreviewWindow(package)
        {
            Owner = this
        };
        if (previewWindow.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var records = previewWindow.ImportRecords;
            _localStore.CreatePackage(records.Package, records.Cards, records.ImportedAt);
            RefreshPackageList(records.Package.Id);
            MessageBox.Show(
                UiText.Format(
                    "ImportCompletedMessage",
                    _uiLanguage,
                    records.Package.Name,
                    records.Cards.Count),
                Text("ImportCompletedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (LocalStorageException exception)
        {
            StorageErrorDialog.Show(this, "PackageSaveFailed", exception);
        }
    }

    private void PackagesList_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPackages)
        {
            return;
        }

        PackageNameTextBox.Text = SelectedPackage?.Package.Name ?? string.Empty;
        UpdatePackageActions();
        RefreshPackageCards(SelectedPackage);
        RefreshStatistics();
    }

    private void PackageCardsList_SelectionChanged(object sender, RoutedEventArgs e)
    {
        UpdatePackageCardActions();
        UpdateCardActions();
    }

    private void AddCard_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage
            || selectedPackage.CardCount >= PackageImportParser.MaximumCards)
        {
            return;
        }

        var editor = new CardEditorWindow(card: null, _uiLanguage)
        {
            Owner = this
        };
        if (editor.ShowDialog() != true || editor.EditedContent is not { } content)
        {
            return;
        }

        try
        {
            var card = _localStore.CreateCard(
                selectedPackage.Package.Id,
                content,
                DateTimeOffset.UtcNow);
            RefreshPackageList(selectedPackage.Package.Id, card.Id);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("CardNotSaved", exception);
            RefreshPackageList(selectedPackage.Package.Id);
        }
        catch (ArgumentOutOfRangeException)
        {
            MessageBox.Show(
                this,
                Text("CardLimitReached"),
                Text("CardEditorInvalidTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            RefreshPackageList(selectedPackage.Package.Id);
        }
    }

    private void EditCard_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage
            || PackageCardsList.SelectedItem is not PackageCardItem selectedCard)
        {
            return;
        }

        var editor = new CardEditorWindow(selectedCard.Card, _uiLanguage)
        {
            Owner = this
        };
        if (editor.ShowDialog() != true || editor.EditedContent is not { } content)
        {
            return;
        }

        try
        {
            if (!_localStore.UpdateCard(selectedCard.Card.Id, content))
            {
                MessageBox.Show(
                    this,
                    Text("CardMissing"),
                    Text("CardEditorInvalidTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList(selectedPackage.Package.Id);
                return;
            }

            RefreshPackageList(selectedPackage.Package.Id, selectedCard.Card.Id);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("CardNotSaved", exception);
            RefreshPackageList(selectedPackage.Package.Id, selectedCard.Card.Id);
        }
    }

    private void SetActivePackage_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage
            || selectedPackage.Package.Id == _activePackageId)
        {
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with
            {
                ActivePackageId = selectedPackage.Package.Id
            });
            RefreshPackageList(selectedPackage.Package.Id);
            RefreshAssistantControls();
            RefreshScheduledReviewInvitation();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageSelectionNotSaved", exception);
            RefreshPackageList(selectedPackage.Package.Id);
        }
    }

    private void RenamePackage_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage)
        {
            return;
        }

        try
        {
            if (!_localStore.RenamePackage(selectedPackage.Package.Id, PackageNameTextBox.Text))
            {
                MessageBox.Show(
                    Text("PackageMissing"),
                    Text("RenameFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList();
                return;
            }

            RefreshPackageList();
        }
        catch (ArgumentException exception)
        {
            MessageBox.Show(
                TranslatePackageNameError(exception),
                Text("PackageNameInvalid"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageNotRenamed", exception);
        }
    }

    private void DeletePackage_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage)
        {
            return;
        }

        var confirmation = MessageBox.Show(
            this,
            UiText.Format("ConfirmDeleteMessage", _uiLanguage, selectedPackage.Package.Name),
            Text("ConfirmDeleteTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            if (settings.ActivePackageId == selectedPackage.Package.Id)
            {
                _localStore.SaveSettings(settings with { AssistantEnabled = false });
                _assistantSession.Pause();
                _presentedCardIds.Clear();
                _activePromptWindow?.CloseIfOpen();
                RefreshAssistantControls();
            }

            if (!_localStore.DeletePackage(selectedPackage.Package.Id))
            {
                MessageBox.Show(
                    Text("PackageMissing"),
                    Text("DeleteFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList();
                return;
            }

            RefreshPackageList();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageNotDeleted", exception);
        }
    }

    private void DeleteCard_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage
            || SelectedPackageCard is not { } selectedCard)
        {
            return;
        }

        var confirmation = MessageBox.Show(
            this,
            UiText.Format(
                "ConfirmDeleteCardMessage",
                _uiLanguage,
                selectedCard.Question),
            Text("ConfirmDeleteTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            if (!_localStore.DeleteCard(selectedPackage.Package.Id, selectedCard.Card.Id))
            {
                MessageBox.Show(
                    Text("CardMissing"),
                    Text("DeleteFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList(selectedPackage.Package.Id);
                return;
            }

            if (_activePromptWindow?.CardId == selectedCard.Card.Id)
            {
                _activePromptWindow.CloseAfterCardDeletion();
            }

            RefreshPackageList(selectedPackage.Package.Id);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("CardNotDeleted", exception);
        }
    }

    private void DownloadImportTemplate_Click(object sender, RoutedEventArgs e)
    {
        var fileDialog = new SaveFileDialog
        {
            Title = Text("TemplateSaveTitle"),
            Filter = Text("ImportFileFilter"),
            DefaultExt = ".json",
            FileName = Text("TemplateFileName"),
            AddExtension = true,
            OverwritePrompt = true,
            ValidateNames = true
        };

        if (fileDialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(
                fileDialog.FileName,
                PackageImportTemplate.CreateJson(),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            MessageBox.Show(
                UiText.Format(
                    "TemplateSavedMessage",
                    _uiLanguage,
                    Environment.NewLine,
                    fileDialog.FileName),
                Text("TemplateSavedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (IOException exception)
        {
            ShowTemplateSaveError(exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            ShowTemplateSaveError(exception);
        }
        catch (ArgumentException exception)
        {
            ShowTemplateSaveError(exception);
        }
        catch (System.Security.SecurityException exception)
        {
            ShowTemplateSaveError(exception);
        }
    }

    private void ShowTemplateSaveError(Exception exception)
    {
        MessageBox.Show(
            UiText.Format("TemplateSaveFailed", _uiLanguage, exception.Message),
            Text("SaveErrorTitle"),
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private void UpdateAssistantState(bool isActive)
    {
        try
        {
            var settings = _localStore.GetSettings();
            if (isActive
                && (settings.ActivePackageId is not { } activePackageId
                    || !_localStore.GetPackageSummaries().Any(
                        summary => summary.Package.Id == activePackageId
                            && summary.CardCount > 0)))
            {
                MessageBox.Show(
                    Text("SelectPackageForReview"),
                    Text("ActivationFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshAssistantControls();
                return;
            }

            _localStore.SaveSettings(settings with { AssistantEnabled = isActive });
            if (isActive)
            {
                _assistantSession.StartImmediately();
                _reviewTimer.Start();
            }
            else
            {
                _assistantSession.Pause();
                _presentedCardIds.Clear();
                _activePromptWindow?.CloseIfOpen();
            }

            RefreshAssistantControls();
        }
        catch (LocalStorageException exception)
        {
            StorageErrorDialog.Show(this, "AssistantSettingsFailure", exception);
        }
    }

    private void ReviewTimer_Tick(object? sender, EventArgs e)
    {
        RefreshAssistantControls();
        if (!_companionDisplayStateMachine.IsHidden)
        {
            DismissScheduledReviewInvitation();
            if (_assistantSession.CanPresent)
            {
                PresentNextReviewCard(showNoCardMessage: false);
            }

            return;
        }

        RefreshScheduledReviewInvitation();
    }

    private void SystemEvents_SessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        var isLocked = e.Reason switch
        {
            SessionSwitchReason.SessionLock
                or SessionSwitchReason.RemoteDisconnect
                or SessionSwitchReason.ConsoleDisconnect => true,
            SessionSwitchReason.SessionUnlock
                or SessionSwitchReason.SessionLogon
                or SessionSwitchReason.RemoteConnect
                or SessionSwitchReason.ConsoleConnect => false,
            _ => (bool?)null
        };
        if (isLocked is not { } locked)
        {
            return;
        }

        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_isClosed)
            {
                return;
            }

            _isSystemLocked = locked;
            UpdateSystemAvailability();
        }));
    }

    private void SystemEvents_PowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        var isSuspended = e.Mode switch
        {
            PowerModes.Suspend => true,
            PowerModes.Resume => false,
            _ => (bool?)null
        };
        if (isSuspended is not { } suspended)
        {
            return;
        }

        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_isClosed)
            {
                return;
            }

            _isSystemSuspended = suspended;
            UpdateSystemAvailability();
        }));
    }

    private void UpdateSystemAvailability()
    {
        if (_isSystemLocked || _isSystemSuspended)
        {
            _assistantSession.Suspend();
            _presentedCardIds.Clear();
            _activePromptWindow?.CloseIfOpen();
        }
        else
        {
            _assistantSession.Resume();
        }

        RefreshAssistantControls();
    }

    private void PresentNextReviewCard(bool showNoCardMessage = true, bool manual = false)
    {
        if (_isClosed
            || !_assistantSession.IsActive
            || (manual ? !_assistantSession.CanPresentManually : !_assistantSession.CanPresent))
        {
            return;
        }

        try
        {
            var activePackageId = _localStore.GetSettings().ActivePackageId;
            if (activePackageId is null)
            {
                if (showNoCardMessage)
                {
                    MessageBox.Show(
                        Text("SelectPackageForReview"),
                        Text("NoCardsAvailable"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                return;
            }

            var cardId = _localStore.GetNextReviewCardId(
                activePackageId,
                DateTimeOffset.UtcNow,
                _lastReviewCardId,
                manual || !_assistantSession.IsSeriesActive ? null : _presentedCardIds);
            if (cardId is null)
            {
                if (!manual)
                {
                    _assistantSession.EndSeries();
                    _presentedCardIds.Clear();
                    RefreshAssistantControls();
                }

                if (showNoCardMessage)
                {
                    MessageBox.Show(
                        Text("NoCardDue"),
                        Text("ReviewCompleted"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                return;
            }

            var card = _localStore.GetCards(activePackageId).FirstOrDefault(
                candidate => candidate.Id == cardId);
            if (card is null)
            {
                throw new LocalStorageException(
                    Text("ReviewCardMissing"),
                    new InvalidOperationException($"Carte introuvable : {cardId}."));
            }

            var canBegin = manual
                ? _assistantSession.TryBeginManualPresentation(hasEligibleCard: true)
                : _assistantSession.TryBeginPresentation(hasEligibleCard: true);
            if (!canBegin)
            {
                return;
            }

            if (!manual)
            {
                if (_assistantSession.QuestionsPresentedInSeries == 0)
                {
                    _presentedCardIds.Clear();
                }

                _presentedCardIds.Add(card.Id);
            }

            RefreshAssistantControls();
            ShowReviewBubble(card);
        }
        catch (LocalStorageException exception)
        {
            _reviewTimer.Stop();
            _assistantSession.Pause();
            _presentedCardIds.Clear();
            RefreshAssistantControls();
            ShowPackageStorageError("ReviewPromptNotSaved", exception);
        }
    }

    private void RefreshScheduledReviewInvitation()
    {
        if (_companionDisplayStateMachine.IsHidden && HasEligibleScheduledReviewCard())
        {
            _companionDisplayStateMachine.TryShowInvitation();
            return;
        }

        DismissScheduledReviewInvitation();
    }

    private bool HasEligibleScheduledReviewCard()
    {
        if (_isClosed
            || _isSystemLocked
            || _isSystemSuspended
            || !_assistantSession.CanPresent
            || !_companionDisplayStateMachine.IsHidden
            || _companionDisplayStateMachine.IsQuestionDisplayed
            || _activePromptWindow is not null)
        {
            return false;
        }

        try
        {
            var activePackageId = _localStore.GetSettings().ActivePackageId;
            return activePackageId is not null
                && _localStore.GetNextReviewCardId(
                    activePackageId,
                    DateTimeOffset.UtcNow,
                    _lastReviewCardId,
                    _assistantSession.IsSeriesActive ? _presentedCardIds : null) is not null;
        }
        catch (LocalStorageException exception)
        {
            _reviewTimer.Stop();
            _assistantSession.Pause();
            _presentedCardIds.Clear();
            DismissScheduledReviewInvitation();
            RefreshAssistantControls();
            ShowPackageStorageError("ReviewPromptNotSaved", exception);
            return false;
        }
    }

    private void ShowReviewInvitationWindow()
    {
        if (_reviewInvitationWindow is not null
            || !_companionDisplayStateMachine.IsHidden
            || !_companionDisplayStateMachine.IsInvitationDisplayed)
        {
            return;
        }

        var invitation = new ReviewInvitationWindow();
        invitation.Accepted += ReviewInvitation_Accepted;
        invitation.Closed += (_, _) => ReviewInvitation_Closed(invitation);
        invitation.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
        _reviewInvitationWindow = invitation;
        invitation.Show();
    }

    private void ReviewInvitation_Accepted(object? sender, EventArgs e)
    {
        if (sender is not ReviewInvitationWindow invitation
            || !ReferenceEquals(_reviewInvitationWindow, invitation))
        {
            return;
        }

        DismissScheduledReviewInvitation();
        if (HasEligibleScheduledReviewCard())
        {
            PresentNextReviewCard(showNoCardMessage: false);
        }
    }

    private void ReviewInvitation_Closed(ReviewInvitationWindow invitation)
    {
        if (!ReferenceEquals(_reviewInvitationWindow, invitation))
        {
            return;
        }

        _reviewInvitationWindow = null;
        invitation.Accepted -= ReviewInvitation_Accepted;
        _companionDisplayStateMachine.DismissInvitation();
    }

    private void DismissScheduledReviewInvitation()
    {
        _companionDisplayStateMachine.DismissInvitation();
        CloseReviewInvitationWindow();
    }

    private void CloseReviewInvitationWindow()
    {
        var invitation = _reviewInvitationWindow;
        _reviewInvitationWindow = null;
        if (invitation is null)
        {
            return;
        }

        invitation.Accepted -= ReviewInvitation_Accepted;
        invitation.Close();
    }

    private void ShowReviewBubble(CardRecord card)
    {
        var solicitationId = Guid.NewGuid().ToString("N");
        var promptWindow = new ReviewPromptWindow(card, _localStore);
        promptWindow.Closed += (_, _) => ReviewBubble_Closed(promptWindow, card.Id, solicitationId);
        _activePromptWindow = promptWindow;
        _characterStateMachine.BeginQuestion(solicitationId);
        _companionDisplayStateMachine.BeginQuestion();
        _companionWindow.IsQuestionDisplayed = true;
        try
        {
            if (!_companionWindow.IsVisible)
            {
                _companionWindow.Show();
            }

            promptWindow.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
            promptWindow.Show();
        }
        catch
        {
            _activePromptWindow = null;
            _companionWindow.IsQuestionDisplayed = false;
            _companionDisplayStateMachine.CompleteQuestion();
            _characterStateMachine.CompleteSolicitation(solicitationId, null);
            _assistantSession.CompletePresentation(hasMoreEligibleCards: false);
            throw;
        }
    }

    private void ReviewBubble_Closed(ReviewPromptWindow promptWindow, string cardId, string solicitationId)
    {
        if (!ReferenceEquals(_activePromptWindow, promptWindow))
        {
            return;
        }

        _activePromptWindow = null;
        var hasMoreEligibleCards = false;
        if (!_isClosed
            && !promptWindow.HasStorageFailure
            && !promptWindow.PauseRequested
            && promptWindow.RecordedOutcome is { } outcome
            && outcome != ReviewOutcome.NoResult
            && _assistantSession.IsSeriesActive
            && !_assistantSession.WillEndSeriesAfterCurrentPresentation)
        {
            try
            {
                var activePackageId = _localStore.GetSettings().ActivePackageId;
                hasMoreEligibleCards = activePackageId is not null
                    && _localStore.GetNextReviewCardId(
                        activePackageId,
                        DateTimeOffset.UtcNow,
                        cardId,
                        _presentedCardIds) is not null;
            }
            catch (LocalStorageException exception)
            {
                _reviewTimer.Stop();
                _assistantSession.Pause();
                _presentedCardIds.Clear();
                RefreshAssistantControls();
                ShowPackageStorageError("ReviewPromptNotSaved", exception);
            }
        }

        _assistantSession.CompletePresentation(
            promptWindow.RecordedOutcome ?? ReviewOutcome.NoResult,
            hasMoreEligibleCards);
        if (!_assistantSession.IsSeriesActive)
        {
            _presentedCardIds.Clear();
        }

        if (_isClosed)
        {
            return;
        }

        RefreshAssistantControls();
        if (promptWindow.HasReviewEvent)
        {
            _lastReviewCardId = cardId;
        }

        _companionDisplayStateMachine.CompleteQuestion();
        _characterStateMachine.CompleteSolicitation(solicitationId, promptWindow.RecordedOutcome);
        if (promptWindow.HasStorageFailure)
        {
            _reviewTimer.Stop();
            _assistantSession.Pause();
            _presentedCardIds.Clear();
            RefreshAssistantControls();
        }
        RefreshStatistics();
        if (promptWindow.PauseRequested)
        {
            UpdateAssistantState(isActive: false);
        }
    }

    private void RefreshAssistantPreferences()
    {
        try
        {
            _isRefreshingPreferences = true;
            var settings = _localStore.GetSettings();
            QuestionsPerSeriesTextBox.Text = settings.QuestionsPerSeries
                .ToString(CultureInfo.InvariantCulture);
            IntervalMinutesTextBox.Text = (settings.IntervalSeconds / 60)
                .ToString(CultureInfo.InvariantCulture);
            UiLanguageComboBox.SelectedValue = settings.UiLanguage;
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
        }
        finally
        {
            _isRefreshingPreferences = false;
        }
    }

    private void ShowSettingsStorageError(LocalStorageException exception)
    {
        StorageErrorDialog.Show(this, "PreferencesFailure", exception);
    }

    private void RefreshAssistantControls()
    {
        var hasUsablePackage = SelectedPackage is { CardCount: > 0 };
        ActivePackageStatus.Text = SelectedPackage is { } selectedPackage
            ? UiText.Format("ActivePackageStatus", _uiLanguage, selectedPackage.Package.Name)
            : Text("NoActivePackageStatus");
        _companionWindow.IsAssistantActive = _assistantSession.IsActive;
        _companionDisplayStateMachine.SetPaused(!_assistantSession.IsActive);
        AssistantStatus.Text = _assistantSession.IsActive
            ? Text("AssistantStarted")
            : Text("AssistantStopped");
        NextSeriesStatus.Text = GetNextSeriesStatus(hasUsablePackage);
        StartButton.IsEnabled = !_assistantSession.IsActive && hasUsablePackage;
        PauseButton.IsEnabled = _assistantSession.IsActive;
        PresentReviewButton.IsEnabled = hasUsablePackage && _assistantSession.CanPresentManually;
        RefreshCompanionVisibilityButton();
        RefreshCompanionWanderingButton();
    }

    private string GetNextSeriesStatus(bool hasUsablePackage)
    {
        if (!hasUsablePackage)
        {
            return Text("SelectPackageForReview");
        }

        if (!_assistantSession.IsActive)
        {
            return Text("NextSeriesWhenStopped");
        }

        if (_activePromptWindow is { IsClosing: false })
        {
            return _assistantSession.IsSeriesActive
                ? UiText.Format(
                    "SeriesInProgress",
                    _uiLanguage,
                    _assistantSession.QuestionsPresentedInSeries + 1,
                    _assistantSession.SeriesTarget)
                : Text("ManualReviewInProgress");
        }

        if (_assistantSession.IsSeriesActive)
        {
            return Text("NextSeriesQuestionAvailable");
        }

        return _assistantSession.CanPresent
            ? Text("NextSeriesAvailable")
            : UiText.Format(
                "NextSeriesScheduled",
                _uiLanguage,
                _assistantSession.NextPresentationAt.ToLocalTime().ToString(
                    "g",
                    CultureInfo.CurrentCulture));
    }

    private void RefreshCompanionVisibilityButton()
    {
        CompanionVisibilityButton.Content = Text(
            _companionDisplayStateMachine.IsHidden ? "ShowCompanion" : "HideCompanion");
        CompanionVisibilityButton.IsEnabled = !_companionDisplayStateMachine.IsQuestionDisplayed;
    }

    private void RefreshCompanionWanderingButton() =>
        CompanionWanderingButton.Content = Text(
            _companionWanderingEnabled ? "DisableCompanionWandering" : "EnableCompanionWandering");

    private void RefreshPackageList(
        string? preferredPackageId = null,
        string? preferredCardId = null)
    {
        try
        {
            _isRefreshingPackages = true;
            var summaries = _localStore.GetPackageSummaries();
            var activePackageId = _localStore.GetSettings().ActivePackageId;
            var previouslyBrowsedPackageId = SelectedPackage?.Package.Id;
            _activePackageId = activePackageId;
            var packageItems = summaries
                .Select(summary => new PackageListItem(
                    summary,
                    summary.Package.Id == activePackageId ? Text("ActivePackageBadge") : string.Empty))
                .ToArray();
            PackagesList.ItemsSource = packageItems;
            PackagesList.SelectedItem = packageItems.FirstOrDefault(
                item => item.Summary.Package.Id
                    == (preferredPackageId ?? previouslyBrowsedPackageId))
                ?? packageItems.FirstOrDefault(
                    item => item.Summary.Package.Id == activePackageId)
                ?? packageItems.FirstOrDefault();
            PackageListStatusText.Text = packageItems.Length == 0
                ? Text("NoPackagesAvailable")
                : string.Empty;
            PackageActiveStatusText.Text = packageItems
                .FirstOrDefault(item => item.Summary.Package.Id == activePackageId) is { } activePackage
                ? UiText.Format(
                    "ActivePackageStatus",
                    _uiLanguage,
                    activePackage.Summary.Package.Name)
                : Text("NoActivePackageStatus");
            PackageNameTextBox.Text = SelectedPackage?.Package.Name ?? string.Empty;
            UpdatePackageActions();
            RefreshPackageCards(SelectedPackage, preferredCardId);
            RefreshStatisticsPackageOptions(summaries);
            RefreshStatistics();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageListNotLoaded", exception);
            PackagesList.ItemsSource = Array.Empty<PackageListItem>();
            PackagesList.SelectedItem = null;
            _activePackageId = null;
            PackageListStatusText.Text = Text("PackageListNotLoaded");
            PackageActiveStatusText.Text = Text("NoActivePackageStatus");
            PackageNameTextBox.Clear();
            UpdatePackageActions();
            RefreshPackageCards(null);
            PackageStatisticsText.Text = Text("StatisticsNotLoaded");
            GlobalStatisticsText.Text = Text("StatisticsNotLoaded");
            ClearStatisticsSummary();
            StatisticsSummaryErrorState.Visibility = Visibility.Visible;
            ClearStatisticsTimeline();
            StatisticsTimelineErrorState.Visibility = Visibility.Visible;
        }
        finally
        {
            _isRefreshingPackages = false;
        }

        RefreshAssistantControls();
    }

    private void RefreshStatistics()
    {
        try
        {
            var now = DateTimeOffset.UtcNow;
            var packageId = SelectedPackage?.Package.Id;
            PackageStatisticsText.Text = packageId is null
                ? Text("NoPackageSelectedForStatistics")
                : FormatStatistics(_localStore.GetReviewStatistics(
                    packageId,
                    now));
            GlobalStatisticsText.Text = FormatStatistics(
                _localStore.GetReviewStatistics(null, now));
        }
        catch (LocalStorageException exception)
        {
            PackageStatisticsText.Text = Text("StatisticsNotLoaded");
            GlobalStatisticsText.Text = Text("StatisticsNotLoaded");
            ShowPackageStorageError("StatisticsNotLoaded", exception);
        }

        RefreshStatisticsSummary();
        RefreshStatisticsTimeline();
    }

    private void RefreshStatisticsPackageOptions(
        IReadOnlyList<PackageSummary> summaries)
    {
        var selectedPackageId = SelectedStatisticsPackage?.PackageId;
        var options = new List<StatisticsPackageOption>
        {
            new(null, Text("StatisticsGlobalScope"))
        };
        options.AddRange(summaries.Select(summary =>
            new StatisticsPackageOption(summary.Package.Id, summary.Package.Name)));

        _isRefreshingStatisticsFilters = true;
        try
        {
            StatisticsPackageComboBox.ItemsSource = options;
            StatisticsPackageComboBox.SelectedItem = options.FirstOrDefault(
                option => option.PackageId == selectedPackageId) ?? options[0];
        }
        finally
        {
            _isRefreshingStatisticsFilters = false;
        }
    }

    private void RefreshStatisticsTimeline()
    {
        if (StatisticsPackageComboBox.SelectedItem is not StatisticsPackageOption selectedScope)
        {
            return;
        }

        StatisticsCurrentScopeText.Text = selectedScope.PackageId is null
            ? Text("StatisticsGlobalScope")
            : UiText.Format("StatisticsPackageScope", _uiLanguage, selectedScope.DisplayName);

        if (StatisticsStartDatePicker.SelectedDate is not DateTime startDateTime
            || StatisticsEndDatePicker.SelectedDate is not DateTime endDateTime)
        {
            ShowStatisticsDateRangeError();
            return;
        }

        var filter = new ReviewTimelineFilter(
            selectedScope.PackageId,
            DateOnly.FromDateTime(startDateTime),
            DateOnly.FromDateTime(endDateTime));
        if (filter.StartDate > filter.EndDate)
        {
            ShowStatisticsDateRangeError();
            return;
        }

        StatisticsFilterErrorText.Visibility = Visibility.Collapsed;
        try
        {
            filter.Validate();
            var timeline = _localStore.GetReviewTimelineStatistics(
                filter.PackageId,
                filter.StartDate,
                filter.EndDate,
                TimeZoneInfo.Local);
            RefreshStatisticsOutcomeDistribution(
                ReviewOutcomeDistributionAggregator.Aggregate(timeline.Periods));
            var hasEvents = timeline.Periods.Any(period => period.Presented > 0);
            if (hasEvents)
            {
                var chart = StatisticsTimelineChartData.Create(timeline, _uiLanguage);
                StatisticsTimelineGranularityText.Text = chart.GranularityLabel;
                StatisticsTimelineAxisMidpointText.Text = chart.AxisMidpoint.ToString(
                    "N0",
                    CultureInfo.CurrentCulture);
                StatisticsTimelineAxisMaximumText.Text = chart.AxisMaximum.ToString(
                    "N0",
                    CultureInfo.CurrentCulture);
                StatisticsTimelinePeriodsView.ItemsSource = chart.Periods;
            }
            else
            {
                StatisticsTimelinePeriodsView.ItemsSource = null;
            }

            StatisticsTimelineChart.Visibility = hasEvents
                ? Visibility.Visible
                : Visibility.Collapsed;
            StatisticsTimelineEmptyState.Visibility = hasEvents
                ? Visibility.Collapsed
                : Visibility.Visible;
            StatisticsTimelineErrorState.Visibility = Visibility.Collapsed;
        }
        catch (LocalStorageException exception)
        {
            ClearStatisticsTimeline();
            StatisticsTimelineErrorState.Visibility = Visibility.Visible;
            ShowPackageStorageError("StatisticsNotLoaded", exception);
        }
    }

    private void RefreshStatisticsOutcomeDistribution(
        ReviewOutcomeDistribution distribution)
    {
        var hasAssessments = distribution.Total > 0;
        StatisticsOutcomeDistributionView.ItemsSource = hasAssessments
            ? CreateStatisticsOutcomeRows(distribution)
            : null;
        StatisticsOutcomeDistributionView.Visibility = hasAssessments
            ? Visibility.Visible
            : Visibility.Collapsed;
        StatisticsOutcomeEmptyState.Visibility = hasAssessments
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private IReadOnlyList<StatisticsOutcomeRow> CreateStatisticsOutcomeRows(
        ReviewOutcomeDistribution distribution)
    {
        var total = (double)distribution.Total;
        return
        [
            CreateStatisticsOutcomeRow(
                "ReviewAgainCount",
                distribution.Again,
                total,
                Brushes.Firebrick),
            CreateStatisticsOutcomeRow(
                "ReviewHardCount",
                distribution.Hard,
                total,
                Brushes.SaddleBrown),
            CreateStatisticsOutcomeRow(
                "ReviewGoodCount",
                distribution.Good,
                total,
                Brushes.RoyalBlue),
            CreateStatisticsOutcomeRow(
                "ReviewEasyCount",
                distribution.Easy,
                total,
                Brushes.DarkGreen)
        ];
    }

    private StatisticsOutcomeRow CreateStatisticsOutcomeRow(
        string labelKey,
        int count,
        double total,
        Brush barBrush)
    {
        var label = Text(labelKey);
        return new StatisticsOutcomeRow(
            label,
            count,
            count / total,
            barBrush,
            UiText.Format(
                "StatisticsOutcomeAccessibleValue",
                _uiLanguage,
                label,
                count));
    }

    private void RefreshStatisticsSummary()
    {
        if (SelectedStatisticsPackage is not { } selectedScope)
        {
            ClearStatisticsSummary();
            StatisticsSummaryErrorState.Visibility = Visibility.Visible;
            return;
        }

        var scopeName = selectedScope.PackageId is null
            ? Text("StatisticsGlobalScope")
            : UiText.Format("StatisticsPackageScope", _uiLanguage, selectedScope.DisplayName);
        StatisticsSummaryScopeText.Text = UiText.Format(
            "StatisticsCurrentSummaryScope",
            _uiLanguage,
            scopeName);

        try
        {
            var statistics = _localStore.GetReviewStatistics(
                selectedScope.PackageId,
                DateTimeOffset.UtcNow);
            StatisticsSummaryText.Text = FormatStatistics(statistics);
            StatisticsSummaryEmptyState.Visibility = statistics.Presented == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            StatisticsSummaryErrorState.Visibility = Visibility.Collapsed;
        }
        catch (LocalStorageException exception)
        {
            ClearStatisticsSummary();
            StatisticsSummaryErrorState.Visibility = Visibility.Visible;
            ShowPackageStorageError("StatisticsNotLoaded", exception);
        }
    }

    private void ClearStatisticsSummary()
    {
        StatisticsSummaryScopeText.Text = string.Empty;
        StatisticsSummaryText.Text = string.Empty;
        StatisticsSummaryEmptyState.Visibility = Visibility.Collapsed;
        StatisticsSummaryErrorState.Visibility = Visibility.Collapsed;
    }

    private void ShowStatisticsDateRangeError()
    {
        StatisticsFilterErrorText.Visibility = Visibility.Visible;
        ClearStatisticsTimeline();
    }

    private void ClearStatisticsTimeline()
    {
        StatisticsTimelinePeriodsView.ItemsSource = null;
        StatisticsTimelineChart.Visibility = Visibility.Collapsed;
        StatisticsTimelineEmptyState.Visibility = Visibility.Collapsed;
        StatisticsTimelineErrorState.Visibility = Visibility.Collapsed;
        StatisticsOutcomeDistributionView.ItemsSource = null;
        StatisticsOutcomeDistributionView.Visibility = Visibility.Collapsed;
        StatisticsOutcomeEmptyState.Visibility = Visibility.Collapsed;
    }

    private string FormatStatistics(ReviewStatistics statistics)
    {
        var nextDueAt = statistics.NextDueAt?.ToLocalTime().ToString(
            "g",
            CultureInfo.CurrentCulture)
            ?? Text("NoUpcomingDeadline");
        var averageReviewLevel = statistics.AverageReviewLevel?.ToString(
            "0.0",
            CultureInfo.CurrentCulture)
            ?? "—";

        return string.Join(
            Environment.NewLine,
            $"{Text("PromptsShown")}: {statistics.Presented}",
            $"{Text("ReviewAgainCount")}: {statistics.Again}",
            $"{Text("ReviewHardCount")}: {statistics.Hard}",
            $"{Text("ReviewGoodCount")}: {statistics.Good}",
            $"{Text("ReviewEasyCount")}: {statistics.Easy}",
            $"{Text("ReviewPassedCount")}: {statistics.Passed}",
            $"{Text("ReviewNoResultCount")}: {statistics.NoResult}",
            $"{Text("CardsDue")}: {statistics.CardsDue}",
            $"{Text("NextDueDate")}: {nextDueAt}",
            $"{Text("AverageReviewLevel")}: {averageReviewLevel}/5");
    }

    private void UpdatePackageActions()
    {
        var selectedPackage = SelectedPackage;
        RenamePackageButton.IsEnabled = selectedPackage is not null;
        DeletePackageButton.IsEnabled = selectedPackage is not null;
        SetActivePackageButton.IsEnabled = selectedPackage is not null
            && selectedPackage.Package.Id != _activePackageId;
        AddCardButton.IsEnabled = selectedPackage is not null
            && selectedPackage.CardCount < PackageImportParser.MaximumCards;
        UpdatePackageCardActions();
    }

    private void UpdateCardActions() =>
        DeleteCardButton.IsEnabled = SelectedPackage is not null
            && SelectedPackageCard is not null;

    private void UpdatePackageCardActions() =>
        EditCardButton.IsEnabled = SelectedPackage is not null
            && PackageCardsList.SelectedItem is PackageCardItem;

    private void RefreshPackageCards(
        PackageSummary? selectedPackage,
        string? preferredCardId = null)
    {
        PackageCardsHeading.Text = selectedPackage?.Package.Name ?? Text("PackageCardsHeading");
        PackageCardsList.ItemsSource = Array.Empty<PackageCardItem>();
        PackageCardsList.SelectedItem = null;
        if (selectedPackage is null)
        {
            PackageCardsStatusText.Text = PackagesList.Items.Count == 0
                ? Text("NoPackagesAvailable")
                : Text("SelectPackageToViewCards");
            UpdatePackageCardActions();
            UpdateCardActions();
            return;
        }

        try
        {
            var cards = _localStore.GetCards(selectedPackage.Package.Id)
                .Select(card => new PackageCardItem(card))
                .ToArray();
            PackageCardsList.ItemsSource = cards;
            PackageCardsList.SelectedItem = cards.FirstOrDefault(
                card => card.Card.Id == preferredCardId);
            PackageCardsStatusText.Text = cards.Length == 0
                ? Text("PackageHasNoCards")
                : string.Empty;
        }
        catch (LocalStorageException exception)
        {
            PackageCardsStatusText.Text = Text("PackageCardsNotLoaded");
            ShowPackageStorageError("PackageCardsNotLoaded", exception);
        }
        UpdatePackageCardActions();
        UpdateCardActions();
    }

    private void ShowPackageStorageError(string operationKey, LocalStorageException exception)
    {
        StorageErrorDialog.Show(this, operationKey, exception);
    }

    private string Text(string key) => UiText.Get(key, _uiLanguage);

    private string TranslatePackageNameError(ArgumentException exception) =>
        exception.Message.Contains("entre 1 et 100 caractères", StringComparison.Ordinal)
            ? Text("PackageNameValidation")
            : exception.Message;

    private PackageSummary? SelectedPackage =>
        (PackagesList.SelectedItem as PackageListItem)?.Summary;

    private PackageCardItem? SelectedPackageCard =>
        PackageCardsList.SelectedItem as PackageCardItem;

    private sealed record PackageListItem(PackageSummary Summary, string ActiveLabel);

    private sealed record PackageCardItem(CardRecord Card)
    {
        public string Question => Card.Question;
        public string Answer => Card.Answer;
        public string? Explanation => Card.Explanation;
        public string? Language => Card.Language;
        public string TagsDisplay => string.Join(", ", Card.Tags);
    }

    private StatisticsPackageOption? SelectedStatisticsPackage =>
        StatisticsPackageComboBox.SelectedItem as StatisticsPackageOption;

    private sealed record StatisticsPackageOption(string? PackageId, string DisplayName);

    private sealed record StatisticsOutcomeRow(
        string Label,
        int Count,
        double Ratio,
        Brush BarBrush,
        string AccessibleText);

    private enum MainPage
    {
        Home,
        Packages,
        Statistics,
        Avatar
    }
}