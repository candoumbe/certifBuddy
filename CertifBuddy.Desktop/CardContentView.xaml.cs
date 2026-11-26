using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class CardContentView : UserControl
{
    private const double DeckParagraphSpacing = 6;
    private static readonly Thickness DeckLineMargin = new(0, 1, 0, 1);

    public static readonly DependencyProperty CardProperty = DependencyProperty.Register(
        nameof(Card), typeof(CardRecord), typeof(CardContentView),
        new PropertyMetadata(null, CardChanged));

    public static readonly DependencyProperty ShowAnswerProperty = DependencyProperty.Register(
        nameof(ShowAnswer), typeof(bool), typeof(CardContentView),
        new PropertyMetadata(false, ShowAnswerChanged));

    private CardRecord _card => Card ?? throw new InvalidOperationException("No card to display.");
    private readonly List<QcmChoiceView> _qcmChoices = [];
    private readonly List<DeckControlView> _deckControls = [];

    public CardContentView()
    {
        InitializeComponent();
    }

    public CardRecord? Card
    {
        get => (CardRecord?)GetValue(CardProperty);
        set => SetValue(CardProperty, value);
    }

    public bool ShowAnswer
    {
        get => (bool)GetValue(ShowAnswerProperty);
        set => SetValue(ShowAnswerProperty, value);
    }

    private static void CardChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var view = (CardContentView)sender;
        if (e.NewValue is null)
        {
            ((UIElement)view.Content).Visibility = Visibility.Collapsed;
            return;
        }

        ((UIElement)view.Content).Visibility = Visibility.Visible;
        if ((e.OldValue as CardRecord)?.Id != ((CardRecord)e.NewValue).Id)
        {
            view._qcmChoices.Clear();
        }

        view.RefreshCardContent();
    }

    private static void ShowAnswerChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var view = (CardContentView)sender;
        if (view.Card is null)
        {
            return;
        }

        if (view.ShowAnswer)
        {
            view.AnswerPanel.Visibility = Visibility.Visible;
            if (view.Card.DeckContent is not null)
            {
                view.RevealDeckControls();
            }
            else if (view.Card.Type == CardType.Qcm)
            {
                view.RevealQcmChoices();
            }
        }
        else
        {
            view.RefreshCardContent();
        }
    }

    internal void SetPackageName(string? packageName)
    {
        PackageOriginTextBlock.Text = string.IsNullOrWhiteSpace(packageName)
            ? string.Empty
            : UiText.Format("ReviewPackageOrigin", UiResources.CurrentLanguage, packageName);
        PackageOriginTextBlock.Visibility = string.IsNullOrWhiteSpace(packageName)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void RefreshDeckContent(DeckCardV2 content)
    {
        QuestionTextBlock.Visibility = Visibility.Collapsed;
        QuestionImage.Source = null;
        QuestionImage.Visibility = Visibility.Collapsed;
        QuestionImageEnlargeButton.Visibility = Visibility.Collapsed;
        QuestionImageContainer.Visibility = Visibility.Collapsed;
        QuestionImageErrorTextBlock.Visibility = Visibility.Collapsed;
        QcmPanel.Visibility = Visibility.Collapsed;
        QcmSelfAssessmentTextBlock.Visibility = Visibility.Collapsed;
        AnswerTextBlock.Visibility = Visibility.Collapsed;
        AnswerImage.Source = null;
        AnswerImage.Visibility = Visibility.Collapsed;
        AnswerImageEnlargeButton.Visibility = Visibility.Collapsed;
        AnswerImageContainer.Visibility = Visibility.Collapsed;
        AnswerImageErrorTextBlock.Visibility = Visibility.Collapsed;
        ExplanationTextBlock.Visibility = Visibility.Collapsed;

        if (!string.IsNullOrWhiteSpace(content.Instructions))
        {
            RenderDeckSection(
                DeckInstructionsContent,
                content.Instructions,
                DeckSection.Question,
                [],
                new HashSet<string>(StringComparer.Ordinal));
            DeckInstructionsPanel.Visibility = Visibility.Visible;
        }

        RenderDeckSection(
            DeckQuestionPanel,
            content.Question,
            DeckSection.Question,
            content.Elements,
            new HashSet<string>(StringComparer.Ordinal));
        DeckQuestionPanel.Visibility = Visibility.Visible;

        var hasExplicitAnswer = HasVisibleDeckText(content.Answer)
            || content.Elements.Any(element => element is DeckImageV2 { Section: DeckSection.Answer });
        if (hasExplicitAnswer)
        {
            RenderDeckSection(
                DeckAnswerContent,
                content.Answer,
                DeckSection.Answer,
                content.Elements,
                new HashSet<string>(StringComparer.Ordinal));
        }
        else
        {
            var generatedHeading = new TextBlock
            {
                Text = UiText.Get("DeckGeneratedAnswer", UiResources.CurrentLanguage),
                Style = (Style)FindResource("CaptionTextStyle"),
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            DeckAnswerContent.Children.Add(generatedHeading);
            foreach (var control in _deckControls.Select(view => view.Element))
            {
                var answer = control switch
                {
                    DeckCheckboxV2 checkbox => $"{checkbox.Label}: "
                        + UiText.Get(
                            checkbox.Expected == true ? "DeckCheckboxChecked" : "DeckCheckboxUnchecked",
                            UiResources.CurrentLanguage),
                    DeckChoiceControlV2 choice => $"{choice.Label ?? choice.Id}: "
                        + choice.Options.Single(option => option.Id == choice.Expected).Label,
                    _ => string.Empty
                };
                DeckAnswerContent.Children.Add(new TextBlock
                {
                    Text = answer,
                    Style = (Style)FindResource("BodyTextStyle"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 2)
                });
            }
        }

        AnswerCaptionTextBlock.Visibility = Visibility.Visible;
        DeckAnswerContent.Visibility = Visibility.Visible;
        AnswerPanel.Visibility = ShowAnswer ? Visibility.Visible : Visibility.Collapsed;
        if (ShowAnswer)
        {
            RevealDeckControls();
        }
    }

    private void RenderDeckSection(
        StackPanel target,
        string? text,
        DeckSection section,
        IReadOnlyList<DeckElementV2> elements,
        HashSet<string> alreadyRendered)
    {
        target.Children.Clear();
        var usedElements = new HashSet<string>(alreadyRendered, StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(text))
        {
            var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace('\r', '\n')
                .Split('\n');
            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index];
                if (line.Length == 0)
                {
                    if (index < lines.Length - 1)
                    {
                        target.Children.Add(new Border { Height = DeckParagraphSpacing });
                    }

                    continue;
                }

                var block = new TextBlock
                {
                    Style = (Style)FindResource("BodyTextStyle"),
                    FontSize = target == DeckInstructionsContent ? 13 : 15,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = DeckLineMargin
                };
                AppendDeckInlines(block, line, elements, usedElements);
                target.Children.Add(block);
            }
        }

        var separateElements = HasVisibleDeckText(text) || usedElements.Count > alreadyRendered.Count;
        DeckElementV2? previousElement = null;
        foreach (var element in elements.Where(element => element.Section == section))
        {
            if (usedElements.Add(element.Id))
            {
                var consecutiveCheckboxes = previousElement is DeckCheckboxV2 && element is DeckCheckboxV2;
                if (separateElements && !consecutiveCheckboxes && target.Children.Count > 0)
                {
                    if (target.Children[target.Children.Count - 1] is not Border { Child: null })
                    {
                        target.Children.Add(new Border { Height = DeckParagraphSpacing });
                    }
                }

                var visual = BuildDeckElement(element);
                visual.Margin = DeckLineMargin;
                target.Children.Add(visual);
                separateElements = true;
                previousElement = element;
            }
        }
    }

    private void AppendDeckInlines(
        TextBlock block,
        string text,
        IReadOnlyList<DeckElementV2> elements,
        HashSet<string> usedElements)
    {
        var inlines = block.Inlines;
        var tokens = DeckMarkdown.Parse(text);
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (token.Kind == DeckMarkdownKind.Text)
            {
                var end = index + 1;
                while (end < tokens.Count && tokens[end].Kind == DeckMarkdownKind.Text
                    && tokens[end].Bold == token.Bold && tokens[end].Italic == token.Italic)
                {
                    end++;
                }

                // Parser text chunks must not split a URL into separate links.
                token = token with
                {
                    Value = string.Concat(tokens.Skip(index).Take(end - index).Select(part => part.Value))
                };
                index = end - 1;
            }

            if (token.Kind == DeckMarkdownKind.Reference)
            {
                var element = elements.Single(element => element.Id == token.Value);
                if (!usedElements.Add(element.Id))
                {
                    throw new InvalidDataException($"L’élément « {element.Id} » apparaît plusieurs fois.");
                }

                var visual = BuildDeckElement(element);
                visual.SetBinding(MaxWidthProperty, new Binding(nameof(ActualWidth)) { Source = block });
                inlines.Add(new InlineUIContainer(visual)
                {
                    BaselineAlignment = BaselineAlignment.Center
                });
                continue;
            }

            var target = inlines;
            if (token.Bold || token.Italic)
            {
                var span = new Span
                {
                    FontWeight = token.Bold ? FontWeights.Bold : FontWeights.Normal,
                    FontStyle = token.Italic ? FontStyles.Italic : FontStyles.Normal
                };
                inlines.Add(span);
                target = span.Inlines;
            }

            if (token.Kind == DeckMarkdownKind.Text)
            {
                LinkifiedTextBlock.AppendLinks(target, token.Value);
            }
            else
            {
                var run = new Run(token.Value);
                if (token.Kind == DeckMarkdownKind.Code)
                {
                    run.FontFamily = new System.Windows.Media.FontFamily("Consolas");
                }

                target.Add(run);
            }
        }
    }

    private FrameworkElement BuildDeckElement(DeckElementV2 element)
    {
        if (element is DeckImageV2 image)
        {
            try
            {
                var visual = new Image
                {
                    Source = CardImageSource.Load(image.ImageData),
                    MaxWidth = 340,
                    MaxHeight = 200,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(0, 6, 0, 6),
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                if (!string.IsNullOrWhiteSpace(image.Alt))
                {
                    AutomationProperties.SetName(visual, image.Alt);
                }
                return visual;
            }
            catch (Exception exception) when (
                exception is InvalidDataException or IOException or NotSupportedException)
            {
                return new TextBlock
                {
                    Text = UiText.Get("DeckImageCouldNotBeLoaded", UiResources.CurrentLanguage),
                    Style = (Style)FindResource("ValidationTextStyle"),
                    TextWrapping = TextWrapping.Wrap
                };
            }
        }

        if (element is DeckCheckboxV2 checkbox)
        {
            var selector = new CheckBox
            {
                Content = new TextBlock { Text = checkbox.Label, TextWrapping = TextWrapping.Wrap },
                VerticalContentAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(selector, checkbox.Label);
            var status = CreateDeckStatusText();
            var content = new StackPanel();
            content.Children.Add(selector);
            content.Children.Add(status);
            var surface = new Border
            {
                Style = (Style)FindResource("QcmChoiceSurfaceStyle"),
                Margin = new Thickness(0),
                Child = content
            };
            _deckControls.Add(new DeckControlView(
                checkbox,
                selector,
                null,
                surface,
                status,
                []));
            return surface;
        }

        if (element is DeckChoiceControlV2 choice)
        {
            var group = new StackPanel();
            if (!string.IsNullOrWhiteSpace(choice.Label))
            {
                group.Children.Add(new TextBlock
                {
                    Text = choice.Label,
                    Style = (Style)FindResource("CaptionTextStyle"),
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 4)
                });
            }

            if (choice.Kind == DeckElementKind.Select)
            {
                var combo = new ComboBox
                {
                    ItemsSource = choice.Options.Select(option => option.Label).ToArray(),
                    SelectedIndex = -1,
                    MinWidth = 140
                };
                AutomationProperties.SetName(combo, choice.Label ?? choice.Id);
                var placeholder = new TextBlock
                {
                    Text = UiText.Get("DeckSelectPlaceholder", UiResources.CurrentLanguage),
                    Style = (Style)FindResource("SecondaryTextStyle"),
                    FontSize = 15,
                    Margin = new Thickness(8, 0, 30, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                };
                AutomationProperties.SetHelpText(combo, placeholder.Text);
                combo.SelectionChanged += (_, _) => placeholder.Visibility = combo.SelectedIndex < 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                var field = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
                field.Children.Add(combo);
                field.Children.Add(placeholder);
                var status = CreateDeckStatusText();
                group.Children.Add(field);
                group.Children.Add(status);
                _deckControls.Add(new DeckControlView(
                    choice,
                    null,
                    combo,
                    null,
                    status,
                    []));
            }
            else
            {
                var inline = choice.Layout == DeckRadioLayout.Inline;
                Panel optionPanel = group;
                if (inline)
                {
                    var wrap = new WrapPanel();
                    // Bound inline content to the stable view, not the question panel hidden during refresh.
                    wrap.SetBinding(MaxWidthProperty, new Binding(nameof(ActualWidth))
                    {
                        Source = this
                    });
                    group.Children.Add(wrap);
                    optionPanel = wrap;
                }

                var options = new List<DeckOptionView>(choice.Options.Count);
                var groupName = $"Deck_{_card.Id}_{choice.Id}";
                foreach (var option in choice.Options)
                {
                    var selector = new RadioButton
                    {
                        Content = new TextBlock { Text = option.Label, TextWrapping = TextWrapping.Wrap },
                        GroupName = groupName,
                        VerticalContentAlignment = VerticalAlignment.Center
                    };
                    AutomationProperties.SetName(selector, option.Label);
                    var status = CreateDeckStatusText(24);
                    var content = new StackPanel();
                    content.Children.Add(selector);
                    content.Children.Add(status);
                    var surface = new Border
                    {
                        Style = (Style)FindResource("QcmChoiceSurfaceStyle"),
                        Margin = inline ? new Thickness(0, 0, 8, 0) : new Thickness(0, 0, 0, 4),
                        Child = content
                    };
                    if (inline)
                    {
                        surface.SetBinding(MaxWidthProperty, new Binding(nameof(ActualWidth))
                        {
                            Source = optionPanel
                        });
                    }
                    options.Add(new DeckOptionView(option, selector, surface, status));
                    optionPanel.Children.Add(surface);
                }

                _deckControls.Add(new DeckControlView(
                    choice,
                    null,
                    null,
                    null,
                    null,
                    options));
            }

            return group;
        }

        throw new InvalidDataException($"Type d’élément inconnu : {element.Kind}");
    }

    private TextBlock CreateDeckStatusText(double indent = 28) =>
        new()
        {
            Margin = new Thickness(indent, 3, 0, 0),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };

    private static bool HasVisibleDeckText(string? value) => DeckMarkdown.HasVisibleText(value);

    private void RevealDeckControls()
    {
        var language = UiResources.CurrentLanguage;
        foreach (var view in _deckControls)
        {
            if (view.Element is DeckCheckboxV2 checkbox
                && view.Checkbox is { } checkBox
                && view.Surface is { } checkboxSurface
                && view.StatusText is { } checkboxStatus)
            {
                Freeze(checkBox);
                var selected = checkBox.IsChecked == true;
                if (checkbox.Expected == true || (checkbox.Expected == false && selected))
                {
                    var addFeedbackGap = true;
                    if (checkboxSurface.Parent == DeckQuestionPanel)
                    {
                        var nextIndex = DeckQuestionPanel.Children.IndexOf(checkboxSurface) + 1;
                        addFeedbackGap = nextIndex < DeckQuestionPanel.Children.Count
                            && DeckQuestionPanel.Children[nextIndex] is Border { Child: StackPanel nextContent }
                            && nextContent.Children.OfType<CheckBox>().Any();
                    }

                    if (addFeedbackGap)
                    {
                        var margin = checkboxSurface.Margin;
                        checkboxSurface.Margin = new Thickness(margin.Left, margin.Top, margin.Right, 4);
                    }
                }

                if (checkbox.Expected == true && selected)
                {
                    SetDeckStatus(
                        checkboxStatus,
                        UiText.Get("DeckCorrectAnswer", language),
                        "ReviewGoodTextBrush");
                    checkboxSurface.Style = (Style)FindResource("QcmChoiceCorrectSelectedStyle");
                }
                else if (checkbox.Expected == true)
                {
                    SetDeckStatus(
                        checkboxStatus,
                        UiText.Get("DeckCorrectAnswerMissed", language),
                        "ReviewHardTextBrush");
                    checkboxSurface.Style = (Style)FindResource("QcmChoiceCorrectMissedStyle");
                }
                else if (checkbox.Expected == false && selected)
                {
                    SetDeckStatus(
                        checkboxStatus,
                        UiText.Get("DeckIncorrectAnswer", language),
                        "ErrorBrush");
                    checkboxSurface.Style = (Style)FindResource("QcmChoiceIncorrectSelectedStyle");
                }
            }
            else if (view.Element is DeckChoiceControlV2 choice)
            {
                if (choice.Kind == DeckElementKind.Radio)
                {
                    var selected = view.Options.FirstOrDefault(option => option.Selector.IsChecked == true);
                    foreach (var option in view.Options)
                    {
                        Freeze(option.Selector);
                    }

                    if (choice.Expected is not { } expectedId)
                    {
                        continue;
                    }

                    var expected = choice.Options.Single(option => option.Id == expectedId);
                    foreach (var option in view.Options)
                    {
                        option.Surface.Padding = new Thickness(8, 6, 8, 6);
                        if (option.Option.Id == expected.Id && selected?.Option.Id == expected.Id)
                        {
                            SetDeckStatus(option.StatusText, UiText.Get("DeckCorrectAnswer", language), "ReviewGoodTextBrush");
                            option.Surface.Style = (Style)FindResource("QcmChoiceCorrectSelectedStyle");
                        }
                        else if (option.Option.Id == expected.Id)
                        {
                            SetDeckStatus(option.StatusText, UiText.Get("DeckCorrectAnswerMissed", language), "ReviewHardTextBrush");
                            option.Surface.Style = (Style)FindResource("QcmChoiceCorrectMissedStyle");
                        }
                        else if (option.Selector.IsChecked == true)
                        {
                            SetDeckStatus(option.StatusText, UiText.Get("DeckIncorrectAnswer", language), "ErrorBrush");
                            option.Surface.Style = (Style)FindResource("QcmChoiceIncorrectSelectedStyle");
                        }
                    }
                }
                else if (view.Selection is { } selection && view.StatusText is { } status)
                {
                    Freeze(selection);
                    if (choice.Expected is not { } expectedId)
                    {
                        continue;
                    }

                    var expected = choice.Options.Single(option => option.Id == expectedId);
                    var selectedIndex = selection.SelectedIndex;
                    var selectedId = selectedIndex < 0
                        ? null
                        : choice.Options[selectedIndex].Id;
                    if (selectedId == expected.Id)
                    {
                        SetDeckStatus(status, UiText.Get("DeckCorrectAnswer", language), "ReviewGoodTextBrush");
                    }
                    else if (selectedId is null)
                    {
                        SetDeckStatus(
                            status,
                            $"{UiText.Get("DeckCorrectAnswerMissed", language)} : {expected.Label}",
                            "ReviewHardTextBrush");
                    }
                    else
                    {
                        SetDeckStatus(
                            status,
                            $"{UiText.Get("DeckIncorrectAnswer", language)}. "
                                + $"{UiText.Get("DeckCorrectAnswer", language)} : {expected.Label}",
                            "ErrorBrush");
                    }
                }
            }
        }
    }

    private static void Freeze(Control control)
    {
        control.IsHitTestVisible = false;
        control.Focusable = false;
    }

    private void SetDeckStatus(TextBlock status, string text, string brushKey)
    {
        status.Text = text;
        status.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        status.Visibility = Visibility.Visible;
        AutomationProperties.SetHelpText(status, text);
    }

    private void RefreshCardContent()
    {
        var selectedChoices = _qcmChoices
            .Where(view => view.Selector.IsChecked == true)
            .Select(view => view.Choice.Text)
            .ToHashSet(StringComparer.Ordinal);
        _qcmChoices.Clear();
        QcmChoicesPanel.Children.Clear();
        _deckControls.Clear();
        DeckQuestionPanel.Children.Clear();
        DeckAnswerContent.Children.Clear();
        DeckInstructionsContent.Children.Clear();
        DeckInstructionsPanel.Visibility = Visibility.Collapsed;
        DeckQuestionPanel.Visibility = Visibility.Collapsed;
        DeckAnswerContent.Visibility = Visibility.Collapsed;

        if (_card.DeckContent is { } deckContent)
        {
            RefreshDeckContent(deckContent);
            return;
        }

        QuestionTextBlock.Text = _card.Question;
        QuestionTextBlock.Visibility = string.IsNullOrWhiteSpace(_card.Question)
            ? Visibility.Collapsed
            : Visibility.Visible;
        QuestionImage.Source = null;
        QuestionImage.Visibility = Visibility.Collapsed;
        QuestionImageEnlargeButton.Visibility = Visibility.Collapsed;
        QuestionImageContainer.Visibility = Visibility.Collapsed;
        QuestionImageErrorTextBlock.Visibility = Visibility.Collapsed;
        if (_card.ImageData is not null)
        {
            try
            {
                QuestionImage.Source = CardImageSource.Load(_card.ImageData);
                QuestionImage.Visibility = Visibility.Visible;
                QuestionImageEnlargeButton.Visibility = Visibility.Visible;
                QuestionImageContainer.Visibility = Visibility.Visible;
            }
            catch (InvalidDataException)
            {
                QuestionImageErrorTextBlock.Visibility = Visibility.Visible;
            }
        }

        AnswerTextBlock.Text = _card.Answer;
        AnswerTextBlock.Visibility = Visibility.Visible;
        AnswerCaptionTextBlock.Visibility = Visibility.Visible;
        AnswerImage.Source = null;
        AnswerImage.Visibility = Visibility.Collapsed;
        AnswerImageEnlargeButton.Visibility = Visibility.Collapsed;
        AnswerImageContainer.Visibility = Visibility.Collapsed;
        AnswerImageErrorTextBlock.Visibility = Visibility.Collapsed;
        if (_card.AnswerImageData is not null)
        {
            try
            {
                AnswerImage.Source = CardImageSource.Load(_card.AnswerImageData);
                AnswerImage.Visibility = Visibility.Visible;
                AnswerImageEnlargeButton.Visibility = Visibility.Visible;
                AnswerImageContainer.Visibility = Visibility.Visible;
            }
            catch (InvalidDataException)
            {
                AnswerImageErrorTextBlock.Visibility = Visibility.Visible;
            }
        }

        if (!string.IsNullOrWhiteSpace(_card.Explanation))
        {
            ExplanationTextBlock.LinkifiedText = _card.Explanation;
            ExplanationTextBlock.Visibility = Visibility.Visible;
        }
        else
        {
            ExplanationTextBlock.LinkifiedText = string.Empty;
            ExplanationTextBlock.Visibility = Visibility.Collapsed;
        }

        ExplanationTextBlock.Margin = new Thickness(0, 8, 0, 0);
        QcmPanel.Visibility = Visibility.Collapsed;
        QcmSelfAssessmentTextBlock.Visibility = Visibility.Collapsed;
        if (_card.Type == CardType.Qcm)
        {
            BuildQcmChoices(selectedChoices);
        }

        AnswerPanel.Visibility = ShowAnswer ? Visibility.Visible : Visibility.Collapsed;
        if (ShowAnswer && _card.Type == CardType.Qcm)
        {
            RevealQcmChoices();
        }
    }

    private sealed record QcmChoiceView(
        CardChoice Choice,
        Border Surface,
        System.Windows.Controls.Primitives.ToggleButton Selector,
        TextBlock StatusText);

    private sealed record DeckOptionView(
        DeckOptionV2 Option,
        RadioButton Selector,
        Border Surface,
        TextBlock StatusText);

    private sealed record DeckControlView(
        DeckElementV2 Element,
        CheckBox? Checkbox,
        ComboBox? Selection,
        Border? Surface,
        TextBlock? StatusText,
        IReadOnlyList<DeckOptionView> Options);

    private void BuildQcmChoices(IReadOnlySet<string>? selectedChoices = null)
    {
        var language = UiResources.CurrentLanguage;
        var isMultiple = CardChoices.HasMultipleCorrectAnswers(_card.Choices);
        QcmModeTextBlock.Text = UiText.Get(
            isMultiple ? "QcmMultipleAnswersHint" : "QcmSingleAnswerHint",
            language);
        var groupName = $"QcmChoices_{_card.Id}";
        foreach (var choice in _card.Choices)
        {
            var label = new TextBlock
            {
                Text = choice.Text,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 14
            };
            System.Windows.Controls.Primitives.ToggleButton selector = isMultiple
                ? new CheckBox { Content = label }
                : new RadioButton { Content = label, GroupName = groupName };
            selector.VerticalContentAlignment = VerticalAlignment.Center;
            selector.IsChecked = selectedChoices?.Contains(choice.Text) == true;
            AutomationProperties.SetName(selector, choice.Text);

            var status = new TextBlock
            {
                Margin = new Thickness(isMultiple ? 28 : 24, 4, 0, 0),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            var content = new StackPanel();
            content.Children.Add(selector);
            content.Children.Add(status);
            var surface = new Border
            {
                Style = (Style)FindResource("QcmChoiceSurfaceStyle"),
                Child = content
            };
            QcmChoicesPanel.Children.Add(surface);
            _qcmChoices.Add(new QcmChoiceView(choice, surface, selector, status));
        }

        QcmPanel.Visibility = Visibility.Visible;
        var hasCustomAnswer = CardChoices.HasCustomAnswer(_card.Type, _card.Answer, _card.Choices);
        var hasAnswerImage = _card.AnswerImageData is not null;
        AnswerCaptionTextBlock.Visibility = hasCustomAnswer || hasAnswerImage
            ? Visibility.Visible
            : Visibility.Collapsed;
        AnswerTextBlock.Visibility = hasCustomAnswer ? Visibility.Visible : Visibility.Collapsed;
        if (!hasCustomAnswer && !hasAnswerImage)
        {
            ExplanationTextBlock.Margin = new Thickness(0);
        }
    }

    /// <summary>Colors each choice; the self-assessment buttons remain the only recorded result.</summary>
    private void RevealQcmChoices()
    {
        var language = UiResources.CurrentLanguage;
        foreach (var view in _qcmChoices)
        {
            view.Surface.Padding = new Thickness(8, 6, 8, 6);
            // Freeze the selection without the grayed-out disabled look.
            view.Selector.IsHitTestVisible = false;
            view.Selector.Focusable = false;
            var outcome = CardChoices.Evaluate(view.Choice, view.Selector.IsChecked == true);
            var (styleKey, textKey, brushKey) = outcome switch
            {
                QcmChoiceOutcome.CorrectSelected =>
                    ("QcmChoiceCorrectSelectedStyle", "QcmCorrectSelected", "ReviewGoodTextBrush"),
                QcmChoiceOutcome.IncorrectSelected =>
                    ("QcmChoiceIncorrectSelectedStyle", "QcmIncorrectSelected", "ErrorBrush"),
                QcmChoiceOutcome.CorrectMissed =>
                    ("QcmChoiceCorrectMissedStyle", "QcmCorrectMissed", "ReviewHardTextBrush"),
                _ => ((string?)null, (string?)null, (string?)null)
            };
            if (styleKey is null || textKey is null || brushKey is null)
            {
                continue;
            }

            view.Surface.Style = (Style)FindResource(styleKey);
            view.StatusText.Text = UiText.Get(textKey, language);
            view.StatusText.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            view.StatusText.Visibility = Visibility.Visible;
            AutomationProperties.SetHelpText(view.Selector, view.StatusText.Text);
        }

        QcmSelfAssessmentTextBlock.Visibility = Visibility.Visible;
        if (AnswerTextBlock.Visibility != Visibility.Visible
            && AnswerImage.Visibility != Visibility.Visible
            && AnswerImageErrorTextBlock.Visibility != Visibility.Visible
            && ExplanationTextBlock.Visibility != Visibility.Visible)
        {
            AnswerPanel.Visibility = Visibility.Collapsed;
        }
    }

    private void QuestionImageEnlarge_Click(object sender, RoutedEventArgs e)
    {
        ShowImageLarger(QuestionImage);
    }

    private void AnswerImageEnlarge_Click(object sender, RoutedEventArgs e)
    {
        ShowImageLarger(AnswerImage);
    }

    private void ShowImageLarger(Image image)
    {
        var source = image.Source
            ?? throw new InvalidOperationException("The image preview button is only available for a loaded image.");
        var preview = new ImagePreviewWindow(source) { Owner = Window.GetWindow(this) };
        preview.ShowDialog();
    }

}
