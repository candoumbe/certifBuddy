using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using CertifBuddy.Core;
using CertifBuddy.Desktop;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    [WpfApplicationTestMethod]
    public void CardContent_CheckboxCorrectionDistinguishesCorrectMissedIncorrectAndNeutralChoices()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var cases = new (string Id, bool? Expected, bool Selected, string? Status, string Style)[]
        {
            ("CORRECT", true, true, "DeckCorrectAnswer", "QcmChoiceCorrectSelectedStyle"),
            ("MISSED", true, false, "DeckCorrectAnswerMissed", "QcmChoiceCorrectMissedStyle"),
            ("INCORRECT", false, true, "DeckIncorrectAnswer", "QcmChoiceIncorrectSelectedStyle"),
            ("NEUTRAL", false, false, null, "QcmChoiceSurfaceStyle"),
            ("MANUAL-CHECKED", null, true, null, "QcmChoiceSurfaceStyle"),
            ("MANUAL-UNCHECKED", null, false, null, "QcmChoiceSurfaceStyle")
        };
        var content = new DeckCardV2("CHECKBOX-CORRECTION", null, "Select the correct answers", "Explanation",
            cases.Select(item => new DeckCheckboxV2(item.Id, item.Id, item.Expected)).ToArray(), []);
        var view = new CardContentView { Card = CreateCard("PACKAGE", 0) with { DeckContent = content } };
        var panel = (StackPanel)view.FindName("DeckQuestionPanel");
        var choices = panel.Children.OfType<Border>()
            .Where(surface => surface.Child is StackPanel)
            .Select(surface =>
            {
                var children = ((StackPanel)surface.Child).Children;
                return (Surface: surface, Selector: children.OfType<CheckBox>().Single(),
                    Status: children.OfType<TextBlock>().Single());
            }).ToArray();
        Assert.HasCount(cases.Length, choices);
        for (var index = 0; index < cases.Length; index++)
        {
            choices[index].Selector.IsChecked = cases[index].Selected;
            Assert.AreEqual(Visibility.Collapsed, choices[index].Status.Visibility);
        }

        view.ShowAnswer = true;
        for (var index = 0; index < cases.Length; index++)
        {
            var expected = cases[index];
            var choice = choices[index];
            Assert.AreSame(view.FindResource(expected.Style), choice.Surface.Style, expected.Id);
            Assert.AreEqual(expected.Selected, choice.Selector.IsChecked, expected.Id);
            Assert.IsFalse(choice.Selector.IsHitTestVisible, expected.Id);
            Assert.IsFalse(choice.Selector.Focusable, expected.Id);
            if (expected.Status is { } key)
            {
                Assert.AreEqual(Visibility.Visible, choice.Status.Visibility, expected.Id);
                Assert.AreEqual(UiText.Get(key, UiResources.CurrentLanguage), choice.Status.Text, expected.Id);
                Assert.AreEqual(choice.Status.Text, AutomationProperties.GetHelpText(choice.Status), expected.Id);
            }
            else
            {
                Assert.AreEqual(Visibility.Collapsed, choice.Status.Visibility, expected.Id);
                Assert.AreEqual(string.Empty, choice.Status.Text, expected.Id);
            }
        }
    }

    [WpfApplicationTestMethod]
    public void CardContent_SeparatesUnreferencedElementsOnlyAfterVisibleContent()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var first = new DeckCheckboxV2("FIRST", "Premier", true);
        var second = new DeckCheckboxV2("SECOND", "Second", false);
        var image = new DeckImageV2("IMAGE", DeckSection.Question, "a.png", null, CardImageTestData.Png);
        var otherImage = image with { Id = "OTHER-IMAGE" };
        var cases = new (string? Text, IReadOnlyList<DeckElementV2> Elements, int Gaps)[]
        {
            ("Select two answers", [first, second], 1),
            (null, [first, second], 0),
            ("", [first], 0),
            (" \t", [first], 0),
            ("Question", [], 0),
            ("Question {{FIRST}}", [first], 0),
            ("Question {{FIRST}}", [first, second], 1),
            ("{{FIRST}}", [first, second], 1),
            ("Question\n\n", [first, second], 1),
            ("Question", [image, first, second], 2),
            (null, [image, first, second], 1),
            ("Question", [first, image, second], 3),
            ("Question", [image, otherImage], 2),
            ("Question", [new DeckImageV2("IMAGE", DeckSection.Answer, "a.png", null, CardImageTestData.Png)], 0)
        };
        foreach (var (text, elements, expectedGaps) in cases)
        {
            var content = new DeckCardV2("SPACING", null, text, "Answer", elements, []);
            var view = new CardContentView { Card = CreateCard("PACKAGE", 0) with { DeckContent = content } };
            var panel = (StackPanel)view.FindName("DeckQuestionPanel");
            var gaps = panel.Children.OfType<Border>().Where(border => border.Child is null).ToArray();
            Assert.HasCount(expectedGaps, gaps, text ?? "(no text)");
            foreach (var gap in gaps)
            {
                Assert.AreEqual(6, gap.Height);
                Assert.IsGreaterThan(0, panel.Children.IndexOf(gap));
                Assert.IsLessThan(panel.Children.Count - 1, panel.Children.IndexOf(gap));
            }
        }

        foreach (var elements in new DeckElementV2[][]
        {
            [first, second],
            [image, first, second],
            [first, second, image],
            [first, image, second],
            [image, otherImage]
        })
        {
            var content = new DeckCardV2("SPACING", null, "First\nSecond\n\nThird", "Answer", elements, []);
            var view = new CardContentView { Card = CreateCard("PACKAGE", 0) with { DeckContent = content } };
            var panel = (StackPanel)view.FindName("DeckQuestionPanel");
            var window = new Window { Content = view, Width = 650, SizeToContent = SizeToContent.Height };
            try
            {
                window.Show();
                foreach (var revealed in new[] { false, true })
                {
                    view.ShowAnswer = revealed;
                    window.UpdateLayout();
                    var lines = panel.Children.OfType<TextBlock>().ToArray();
                    var lineGap = Gap(lines[0], lines[1]);
                    var paragraphGap = Gap(lines[1], lines[2]);
                    var visuals = panel.Children.OfType<FrameworkElement>()
                        .Where(child => child is not TextBlock and not Border { Child: null }).ToArray();
                    Assert.HasCount(elements.Length, visuals);
                    for (var index = 0; index < visuals.Length; index++)
                    {
                        var consecutiveCheckboxes = index > 0
                            && elements[index - 1] is DeckCheckboxV2 && elements[index] is DeckCheckboxV2;
                        var previous = index == 0 ? lines[2] : visuals[index - 1];
                        var actualGap = Gap(previous, visuals[index]);
                        if (revealed && consecutiveCheckboxes)
                        {
                            Assert.IsGreaterThan(lineGap, actualGap,
                                "Correction feedback keeps extra breathing room between checkbox rows.");
                        }
                        else
                        {
                            Assert.AreEqual(consecutiveCheckboxes ? lineGap : paragraphGap, actualGap, 0.01,
                                $"Spacing before {elements[index].Id}, revealed {revealed}.");
                            if (consecutiveCheckboxes)
                            {
                                Assert.AreEqual(lines[0].ActualHeight, previous.ActualHeight, 0.01,
                                    "Checkbox rows follow the same line rhythm as text.");
                            }
                        }
                    }
                }
            }
            finally
            {
                window.Close();
            }

            double Gap(FrameworkElement before, FrameworkElement after) =>
                after.TranslatePoint(new Point(), view).Y
                - before.TranslatePoint(new Point(), view).Y - before.ActualHeight;
        }
    }

    [WpfApplicationTestMethod]
    public void CardContent_UsesCompactControlsPlaceholderAndNeutralInstructionAndAnswerSurfaces()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        var previousLanguage = UiResources.CurrentLanguage;
        var previousTheme = MagellanTheme.Preference;
        var content = new DeckCardV2("APPEARANCE", "Instructions", "Texte {{CHECK}} {{RADIO}} {{SELECT}}", "Answer",
            [
                new DeckCheckboxV2("CHECK", "Case", true),
                new DeckChoiceControlV2("RADIO", DeckElementKind.Radio, null,
                    [new DeckOptionV2("YES", "Oui"), new DeckOptionV2("NO", "Non"),
                     new DeckOptionV2("OTHER", "Autre")], "YES", DeckRadioLayout.Inline),
                new DeckChoiceControlV2("SELECT", DeckElementKind.Select, null,
                    [new DeckOptionV2("YES", "Oui"), new DeckOptionV2("NO", "Non")], "YES")
            ], []);
        try
        {
            foreach (var (theme, language) in new[] { (ThemePreference.Light, "fr"), (ThemePreference.Dark, "en") })
            {
                MagellanTheme.SetPreference(theme);
                UiResources.SetLanguage(language);
                var view = new CardContentView { Card = CreateCard("PACKAGE", 0) with { DeckContent = content } };
                var window = new Window { Content = view, Width = 650, Height = 500 };
                try
                {
                    window.Show();
                    window.UpdateLayout();
                    var instructions = (Border)view.FindName("DeckInstructionsPanel");
                    Assert.AreEqual(new Thickness(1), instructions.BorderThickness);
                    Assert.AreSame(window.FindResource("NeutralSurfaceBrush"), instructions.Background);
                    var instructionText = ((StackPanel)view.FindName("DeckInstructionsContent"))
                        .Children.OfType<TextBlock>().Single();
                    var question = ((StackPanel)view.FindName("DeckQuestionPanel")).Children.OfType<TextBlock>().Single();
                    Assert.IsLessThan(question.FontSize, instructionText.FontSize);
                    var elements = question.Inlines.OfType<InlineUIContainer>().Select(inline => inline.Child).ToArray();
                    var checkboxSurface = (Border)elements[0];
                    var checkbox = ((StackPanel)checkboxSurface.Child).Children.OfType<CheckBox>().Single();
                    var radioSurfaces = ((StackPanel)elements[1]).Children.OfType<WrapPanel>()
                        .Single().Children.Cast<Border>().ToArray();
                    var radios = radioSurfaces.Select(surface => ((StackPanel)surface.Child)
                        .Children.OfType<RadioButton>().Single()).ToArray();
                    var selectGroup = (StackPanel)elements[2];
                    var field = selectGroup.Children.OfType<Grid>().Single();
                    var select = field.Children.OfType<ComboBox>().Single();
                    var placeholder = field.Children.OfType<TextBlock>().Single();
                    var line = new TextBlock { Text = "Texte", FontFamily = question.FontFamily, FontSize = question.FontSize };
                    line.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    foreach (var control in new Control[] { checkbox, radios[0], select })
                    {
                        Assert.IsGreaterThan(0, control.ActualHeight);
                        Assert.IsLessThanOrEqualTo(line.DesiredSize.Height + 2, control.ActualHeight,
                            $"{control.GetType().Name} must fit a text line plus its border.");
                    }

                    var indicator = (Grid)radios[0].Template.FindName("CircleHost", radios[0]);
                    Assert.AreEqual(14, indicator.ActualWidth);
                    Assert.AreEqual(14, indicator.ActualHeight);
                    var dot = (System.Windows.Shapes.Ellipse)radios[0].Template.FindName("Dot", radios[0]);
                    Assert.AreEqual(6, dot.Width);
                    var regularRadio = new RadioButton { Style = (Style)window.FindResource("SharedRadioButtonStyle") };
                    regularRadio.ApplyTemplate();
                    Assert.AreEqual(18, ((Grid)regularRadio.Template.FindName("CircleHost", regularRadio)).Width,
                        "Radio indicators outside cards keep their existing size.");

                    Assert.AreEqual(-1, select.SelectedIndex);
                    Assert.HasCount(2, select.Items);
                    Assert.AreEqual(UiText.Get("DeckSelectPlaceholder", language), placeholder.Text);
                    Assert.AreEqual(placeholder.Text, AutomationProperties.GetHelpText(select));
                    Assert.AreEqual(Visibility.Visible, placeholder.Visibility);
                    Assert.IsFalse(placeholder.IsHitTestVisible);
                    select.SelectedIndex = 0;
                    Assert.AreEqual(Visibility.Collapsed, placeholder.Visibility);
                    select.SelectedIndex = -1;
                    Assert.AreEqual(Visibility.Visible, placeholder.Visibility);
                    checkbox.IsChecked = true;
                    radios[1].IsChecked = true;
                    view.ShowAnswer = true;
                    window.UpdateLayout();
                    foreach (var surface in radioSurfaces.Take(2).Prepend(checkboxSurface))
                    {
                        Assert.AreEqual(new Thickness(0), surface.BorderThickness);
                        Assert.AreEqual(new Thickness(8, 6, 8, 6), surface.Padding);
                        Assert.IsTrue(((StackPanel)surface.Child).Children.OfType<TextBlock>().Single().IsVisible,
                            "Correction remains visible without a frame.");
                    }

                    Assert.IsGreaterThan(0, checkboxSurface.Margin.Bottom);
                    foreach (var radio in radios)
                    {
                        Assert.AreEqual(radios[0].TranslatePoint(new Point(), view).Y,
                            radio.TranslatePoint(new Point(), view).Y, 0.1,
                            "Radio labels stay aligned even when some options have no feedback.");
                    }

                    var answer = (Border)view.FindName("AnswerPanel");
                    Assert.AreEqual(new Thickness(0), answer.BorderThickness);
                    Assert.AreEqual(UiText.Get("DeckCorrectAnswerMissed", language) + " : Oui",
                        selectGroup.Children.OfType<TextBlock>().Single().Text);
                    Assert.AreEqual(-1, select.SelectedIndex, "The placeholder must never become an answer.");
                }
                finally
                {
                    window.Close();
                }
            }
        }
        finally
        {
            UiResources.SetLanguage(previousLanguage);
            MagellanTheme.SetPreference(previousTheme);
        }
    }

    [WpfApplicationTestMethod]
    public void ReviewPrompt_DeckUrlsAreClickableExceptInsideCodeAndPreserveFormatting()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var longUrl = "https://example.test/" + new string('b', 300);
        var question = new string('a', 250) + $" {longUrl}, "
            + "**https://bold.test/path** *www.italic.test* `https://code.test` "
            + "javascript://unsupported.test file:///local.txt";
        var content = new DeckCardV2("URLS", "See http://instructions.test.", question,
            "See https://answer.test/path_(details).", [], []);
        var prompt = new ReviewPromptWindow(
            CreateCard("PACKAGE", 0) with { DeckContent = content }, Store);
        try
        {
            var instructions = Control<StackPanel>(prompt, "DeckInstructionsContent")
                .Children.OfType<TextBlock>().Single();
            var instructionLink = Assert.ContainsSingle(instructions.Inlines.OfType<Hyperlink>());
            Assert.AreEqual("http://instructions.test/", instructionLink.NavigateUri!.AbsoluteUri);
            var block = Control<StackPanel>(prompt, "DeckQuestionPanel").Children.OfType<TextBlock>().Single();
            var plainLink = Assert.ContainsSingle(block.Inlines.OfType<Hyperlink>());
            Assert.AreEqual(longUrl, plainLink.NavigateUri!.AbsoluteUri,
                "The full URL must survive parser text chunk boundaries.");
            Assert.IsTrue(plainLink.Focusable);
            var styled = block.Inlines.OfType<Span>().Where(span => span is not Hyperlink).ToArray();
            Assert.HasCount(2, styled);
            Assert.AreEqual(FontWeights.Bold, styled[0].FontWeight);
            Assert.AreEqual("https://bold.test/path",
                Assert.ContainsSingle(styled[0].Inlines.OfType<Hyperlink>()).NavigateUri!.AbsoluteUri);
            Assert.AreEqual(FontStyles.Italic, styled[1].FontStyle);
            Assert.AreEqual("https://www.italic.test/",
                Assert.ContainsSingle(styled[1].Inlines.OfType<Hyperlink>()).NavigateUri!.AbsoluteUri);
            var code = Assert.ContainsSingle(block.Inlines.OfType<Run>()
                .Where(run => run.FontFamily.Source == "Consolas"));
            Assert.AreEqual("https://code.test", code.Text);
            Assert.AreEqual(new string('a', 250) + $" {longUrl}, "
                + "https://bold.test/path www.italic.test https://code.test "
                + "javascript://unsupported.test file:///local.txt",
                new TextRange(block.ContentStart, block.ContentEnd).Text);

            Control<Button>(prompt, "RevealAnswerButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var answer = Control<StackPanel>(prompt, "DeckAnswerContent").Children.OfType<TextBlock>().Single();
            Assert.AreEqual("https://answer.test/path_(details)",
                Assert.ContainsSingle(answer.Inlines.OfType<Hyperlink>()).NavigateUri!.AbsoluteUri);
            Assert.AreEqual("See https://answer.test/path_(details).",
                new TextRange(answer.ContentStart, answer.ContentEnd).Text);
        }
        finally
        {
            prompt.CloseIfOpen();
        }
    }

    [WpfApplicationTestMethod]
    public void ReviewPrompt_ReplacingInlineRadioCardsKeepsOptionsVisibleAndResetsSelections()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var deck = new DeckV2("REPLACE", "Replace", null,
            Enumerable.Range(0, 4).Select(index => new DeckCardV2($"CARD-{index}", null,
                $"Question {index}: {{{{CHOICE}}}}", null,
                [new DeckChoiceControlV2("CHOICE", DeckElementKind.Radio, null,
                    [new DeckOptionV2("YES", "Oui"), new DeckOptionV2("NO", "Non")],
                    "YES", DeckRadioLayout.Inline)], [])).ToArray());
        var records = ImportedPackage.FromDeckV2(deck).CreateRecords(deck.Title, DateTimeOffset.UtcNow);
        Store.ApplyDeckImport(records);
        var cards = Store.GetCards(deck.Uid);
        var prompt = new ReviewPromptWindow(cards[0], Store);
        var currentIndex = 0;
        prompt.AnotherQuestionRequested += (_, _) =>
            Assert.IsTrue(prompt.ReplaceCard(cards[++currentIndex], deck.Title));
        try
        {
            prompt.Show();
            for (var index = 0; index < cards.Count; index++)
            {
                if (index > 0)
                {
                    Control<Button>(prompt, "AnotherQuestionButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.AreEqual(cards[index].Id, prompt.CardId);
                }

                prompt.UpdateLayout();
                prompt.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                var question = Control<StackPanel>(prompt, "DeckQuestionPanel");
                var block = question.Children.OfType<TextBlock>().Single();
                var group = (StackPanel)block.Inlines.OfType<InlineUIContainer>().Single().Child;
                var wrap = group.Children.OfType<WrapPanel>().Single();
                var selectors = wrap.Children.Cast<Border>()
                    .Select(surface => ((StackPanel)surface.Child).Children.OfType<RadioButton>().Single())
                    .ToArray();
                Assert.HasCount(2, selectors);
                foreach (var selector in selectors)
                {
                    Assert.IsTrue(selector.IsVisible, $"Card {index}");
                    Assert.IsGreaterThan(0, selector.ActualWidth, $"Card {index}");
                    Assert.IsGreaterThan(0, selector.ActualHeight, $"Card {index}");
                    Assert.IsTrue(selector.IsHitTestVisible && selector.Focusable, $"Card {index}");
                    Assert.IsFalse(selector.IsChecked, $"Card {index}");
                }

                selectors[1].IsChecked = true;
                if (index % 2 == 0)
                {
                    Control<Button>(prompt, "RevealAnswerButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            }
        }
        finally
        {
            prompt.CloseIfOpen();
        }
    }

    [WpfApplicationTestMethod]
    public void CardContent_LongDeckChoiceLabelsWrapWithinAvailableWidth()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var label = string.Join(" ", Enumerable.Repeat("Long choice label", 12));
        foreach (var referenced in new[] { false, true })
        foreach (var kind in new[] { "checkbox", "stacked", "inline" })
        {
            DeckElementV2 element = kind == "checkbox"
                ? new DeckCheckboxV2("CHOICE", label, true)
                : new DeckChoiceControlV2("CHOICE", DeckElementKind.Radio, null,
                    [new DeckOptionV2("A", label), new DeckOptionV2("B", "Short")], "A",
                    kind == "inline" ? DeckRadioLayout.Inline : DeckRadioLayout.Stacked);
            var content = new DeckCardV2("CARD", null, referenced ? "Question: {{CHOICE}}" : "Question",
                "Answer", [element], []);
            var view = new CardContentView { Card = CreateCard("PACKAGE", 0) with { DeckContent = content } };
            var window = new Window { Content = view, Width = 320, Height = 600 };
            try
            {
                window.Show();
                foreach (var width in new[] { 320d, 220d, 420d })
                {
                    window.Width = width;
                    window.UpdateLayout();
                    var question = (StackPanel)view.FindName("DeckQuestionPanel");
                    var visual = referenced
                        ? (FrameworkElement)question.Children.OfType<TextBlock>().Single().Inlines
                            .OfType<InlineUIContainer>().Single().Child
                        : question.Children.OfType<FrameworkElement>()
                            .Single(child => child is Border { Child: StackPanel } or StackPanel);
                    var selector = kind == "checkbox"
                        ? (ToggleButton)((StackPanel)((Border)visual).Child).Children.OfType<CheckBox>().Single()
                        : (ToggleButton)((StackPanel)((Border)(kind == "inline"
                                ? ((StackPanel)visual).Children.OfType<WrapPanel>().Single().Children[0]
                                : ((StackPanel)visual).Children.OfType<Border>().First())).Child)
                            .Children.OfType<RadioButton>().Single();
                    var text = Assert.IsInstanceOfType<TextBlock>(selector.Content);
                    Assert.AreEqual(label, text.Text);
                    Assert.AreEqual(TextWrapping.Wrap, text.TextWrapping);
                    Assert.IsGreaterThan(text.FontSize * 2, text.ActualHeight, $"{kind}, reference {referenced}");
                    var right = text.TranslatePoint(new Point(text.ActualWidth, 0), view).X;
                    Assert.IsLessThanOrEqualTo(view.ActualWidth + 0.5, right,
                        $"{kind}, reference {referenced}, width {width}");
                }
            }
            finally
            {
                window.Close();
            }
        }
    }

    [WpfApplicationTestMethod]
    public void ReviewPrompt_LongInlineRadioLabelRemainsVisibleAfterRevealingAnswer()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var label = string.Join(" ", Enumerable.Repeat("Long choice label", 20));
        var content = new DeckCardV2("CARD", null, "Question: {{CHOICE}}", "Answer",
            [new DeckChoiceControlV2("CHOICE", DeckElementKind.Radio, null,
                [new DeckOptionV2("A", label), new DeckOptionV2("B", "Short")], "A", DeckRadioLayout.Inline)], []);
        var prompt = new ReviewPromptWindow(CreateCard("PACKAGE", 0) with { DeckContent = content }, Store);
        try
        {
            prompt.Show();
            var view = Control<CardContentView>(prompt, "CardContent");
            var block = Control<StackPanel>(prompt, "DeckQuestionPanel").Children.OfType<TextBlock>().Single();
            var group = (StackPanel)block.Inlines.OfType<InlineUIContainer>().Single().Child;
            var surface = (Border)group.Children.OfType<WrapPanel>().Single().Children[0];
            var selector = ((StackPanel)surface.Child).Children.OfType<RadioButton>().Single();
            var text = (TextBlock)selector.Content;
            selector.IsChecked = true;
            foreach (var revealed in new[] { false, true })
            {
                if (revealed)
                {
                    Control<Button>(prompt, "RevealAnswerButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }

                prompt.UpdateLayout();
                Assert.AreEqual(label, text.Text);
                Assert.IsGreaterThan(text.FontSize * 2, text.ActualHeight);
                Assert.IsLessThanOrEqualTo(view.ActualWidth + 0.5,
                    text.TranslatePoint(new Point(text.ActualWidth, 0), view).X);
                Assert.IsTrue(selector.IsChecked);
            }
        }
        finally
        {
            prompt.CloseIfOpen();
        }
    }

    [WpfApplicationTestMethod]
    public void RadioLayout_WrapsInlineOptionsAndPreservesSelectionCorrectionAndKeyboardAccess()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        foreach (var referenced in new[] { false, true })
        {
            var radio = new DeckChoiceControlV2("INLINE", DeckElementKind.Radio, "Inline",
                [new DeckOptionV2("A", "First option"), new DeckOptionV2("B", "Second option")],
                "A", DeckRadioLayout.Inline);
            var content = new DeckCardV2("CARD", null, referenced ? "{{INLINE}}" : "Q", "A",
                [radio, radio with { Id = "STACKED", Label = "Stacked", Layout = DeckRadioLayout.Stacked }], []);
            var view = new CardContentView { Card = CreateCard("PACKAGE", 0) with { DeckContent = content } };
            var window = new Window { Content = view, Width = 650, Height = 500 };
            try
            {
                window.Show();
                window.UpdateLayout();
                var question = (StackPanel)view.FindName("DeckQuestionPanel");
                var group = referenced
                    ? (StackPanel)question.Children.OfType<TextBlock>().Single().Inlines
                        .OfType<InlineUIContainer>().Single().Child
                    : question.Children.OfType<StackPanel>().First();
                var wrap = group.Children.OfType<WrapPanel>().Single();
                var surfaces = wrap.Children.Cast<Border>().ToArray();
                var selectors = surfaces.Select(surface => ((StackPanel)surface.Child)
                    .Children.OfType<RadioButton>().Single()).ToArray();
                Point Position(Border surface) => surface.TranslatePoint(new Point(), wrap);
                Assert.AreEqual(Position(surfaces[0]).Y, Position(surfaces[1]).Y, 0.1);
                Assert.IsGreaterThan(Position(surfaces[0]).X, Position(surfaces[1]).X);
                Assert.AreEqual("First option", AutomationProperties.GetName(selectors[0]));
                Assert.AreEqual("Second option", AutomationProperties.GetName(selectors[1]));
                Assert.IsTrue(selectors.All(selector => selector.Focusable && selector.IsTabStop));
                Assert.IsTrue(selectors[0].Focus());
                Assert.IsTrue(selectors[0].MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
                Assert.IsTrue(selectors[1].IsKeyboardFocused);
                Assert.IsTrue(selectors.All(selector => selector.IsChecked != true));
                selectors[0].IsChecked = true;
                selectors[1].IsChecked = true;
                Assert.IsFalse(selectors[0].IsChecked);

                var stacked = question.Children.OfType<StackPanel>().Last();
                Assert.IsFalse(stacked.Children.OfType<WrapPanel>().Any());
                var stackedSurfaces = stacked.Children.OfType<Border>().ToArray();
                var stackedSelector = ((StackPanel)stackedSurfaces[0].Child).Children.OfType<RadioButton>().Single();
                stackedSelector.IsChecked = true;
                Assert.IsTrue(selectors[1].IsChecked, "Other groups must remain independent.");
                Assert.IsGreaterThan(stackedSurfaces[0].TranslatePoint(new Point(), stacked).Y,
                    stackedSurfaces[1].TranslatePoint(new Point(), stacked).Y);

                window.Width = 180;
                window.UpdateLayout();
                Assert.IsGreaterThan(Position(surfaces[0]).Y, Position(surfaces[1]).Y,
                    "Inline options must wrap at the available width, including inside a reference.");
                window.Width = 650;
                window.UpdateLayout();
                Assert.AreEqual(Position(surfaces[0]).Y, Position(surfaces[1]).Y, 0.1);
                view.ShowAnswer = true;
                Assert.IsTrue(selectors.All(selector => !selector.IsHitTestVisible && !selector.Focusable));
                Assert.AreEqual(UiText.Get("DeckCorrectAnswerMissed", UiResources.CurrentLanguage),
                    ((StackPanel)surfaces[0].Child).Children.OfType<TextBlock>().Single().Text);
                Assert.AreEqual(UiText.Get("DeckIncorrectAnswer", UiResources.CurrentLanguage),
                    ((StackPanel)surfaces[1].Child).Children.OfType<TextBlock>().Single().Text);
            }
            finally
            {
                window.Close();
            }
        }
    }

    [WpfApplicationTestMethod]
    public void PackageQuestions_UsesBubbleRenderingWithoutRecordingReviews()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var content = new DeckCardV2("RICH", "**Consigne**", """
            **Gras** *italique* `{{literal}}` \*texte\*
            - liste
            Choisissez {{SELECT}} https://example.test
            """, "Réponse `code`\n{{IMAGE}}",
            [
                new DeckChoiceControlV2("SELECT", DeckElementKind.Select, "Choix",
                    [new DeckOptionV2("A", "Premier"), new DeckOptionV2("B", "Second")], "A"),
                new DeckChoiceControlV2("RADIO", DeckElementKind.Radio, "Radio inline",
                    [new DeckOptionV2("A", "Premier"), new DeckOptionV2("B", "Second")], "A",
                    DeckRadioLayout.Inline),
                new DeckCheckboxV2("CHECK", "Vrai", true),
                new DeckImageV2("IMAGE", DeckSection.Answer, "image.png", "Illustration", CardImageTestData.Png)
            ], ["test"]);
        var generated = new DeckCardV2("GENERATED", null, "Question", null,
            [new DeckCheckboxV2("CHECK", "Attendu", true)], []);
        var deck = new DeckV2("RENDERING", "Rendu", "fr", [content, generated]);
        var records = ImportedPackage.FromDeckV2(deck).CreateRecords(deck.Title, Utc(2026, 11, 17, 8));
        Store.ApplyDeckImport(records);
        var legacy = CreatePackageData(1);
        Store.CreatePackage(legacy.Package,
            [legacy.Cards[0] with
            {
                Type = CardType.Qcm,
                Choices = [new CardChoice("Premier", true), new CardChoice("Second", false)],
                Explanation = "Explication https://example.test",
                ImageData = CardImageTestData.Png,
                AnswerImageData = CardImageTestData.Png
            }], legacy.Package.CreatedAt);
        foreach (var package in Store.GetPackages())
        {
            var window = new PackageQuestionsWindow(Store, package, "fr");
            try
            {
                window.Show();
                window.UpdateLayout();
                var list = Control<ListBox>(window, "PackageCardsList");
                var cards = Store.GetCards(package.Id);
                for (var index = 0; index < cards.Count; index++)
                {
                    list.ScrollIntoView(list.Items[index]);
                    window.UpdateLayout();
                    var managerView = RowControl<CardContentView>(list, index, "CardContent");
                    var reviewState = Store.GetReviewState(cards[index].Id);
                    var prompt = new ReviewPromptWindow(cards[index], Store);
                    try
                    {
                        var bubbleView = Control<CardContentView>(prompt, "CardContent");
                        Assert.AreEqual(Visibility.Collapsed,
                            ((Border)bubbleView.FindName("AnswerPanel")).Visibility);
                        Control<Button>(prompt, "RevealAnswerButton")
                            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        CollectionAssert.AreEqual(CardVisuals(bubbleView).ToArray(),
                            CardVisuals(managerView).ToArray(), cards[index].Uid);
                        managerView.Card = null;
                        managerView.Card = cards[index];
                        CollectionAssert.AreEqual(CardVisuals(bubbleView).ToArray(),
                            CardVisuals(managerView).ToArray(), "Rebinding a recycled view must restore its content.");
                        Assert.AreEqual(reviewState, Store.GetReviewState(cards[index].Id));
                    }
                    finally
                    {
                        prompt.CloseIfOpen();
                    }
                }
                Assert.IsEmpty(Store.GetReviewEvents(package.Id),
                    "Browsing cards and revealing an unshown bubble must not record a review.");
            }
            finally
            {
                window.Close();
            }
        }
    }

    private static IEnumerable<string> CardVisuals(DependencyObject node)
    {
        var text = node switch
        {
            TextBlock block => new TextRange(block.ContentStart, block.ContentEnd).Text,
            Run run => run.Text,
            ContentControl control => control.Content as string,
            Image { Source: BitmapSource image } => $"{image.PixelWidth}x{image.PixelHeight}",
            _ => null
        };
        var state = node is FrameworkElement element
            ? $"{element.Visibility}:{element.Margin}:{element.Style?.TargetType.Name}"
            : string.Empty;
        var font = node switch
        {
            TextBlock block => $"{block.FontSize}:{block.FontWeight}:{block.FontStyle}:{block.FontFamily}",
            TextElement inline => $"{inline.FontSize}:{inline.FontWeight}:{inline.FontStyle}:{inline.FontFamily}",
            _ => string.Empty
        };
        yield return $"{node.GetType().Name}:{text}:{state}:{font}";
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
        {
            foreach (var value in CardVisuals(child))
            {
                yield return value;
            }
        }
    }

    [WpfApplicationTestMethod]
    public void ReviewPrompt_RendersDeckV2ControlsAndFreezesThemAfterReveal()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);

        var content = new DeckCardV2(
            Guid.NewGuid().ToString("D"),
            """`{{unknown}}` \*literal\*""",
            """
            **Attention** : {{RADIO}} \*literal\* \{{RADIO}} ``a `tick` **plain** {{unknown}}``
            \- literal list
            - actual list
            """,
            null,
            [
                new DeckCheckboxV2("ENABLED", "Activer la fonction", true),
                new DeckCheckboxV2("DISABLED", "Désactiver la fonction", false),
                new DeckChoiceControlV2(
                    "RADIO",
                    DeckElementKind.Radio,
                    null,
                    [
                        new DeckOptionV2("FIRST", "Premier"),
                        new DeckOptionV2("SECOND", "Deuxième")
                    ],
                    "FIRST")
            ],
            []);
        var card = new CardRecord(
            Guid.NewGuid().ToString("D"),
            Guid.NewGuid().ToString("D"),
            0,
            string.Empty,
            string.Empty,
            null,
            "fr",
            DateTimeOffset.UtcNow,
            [])
        {
            DeckContent = content
        };
        var prompt = new ReviewPromptWindow(card, Store);
        try
        {
            var question = Control<StackPanel>(prompt, "DeckQuestionPanel");
            var questionText = Assert.IsInstanceOfType<TextBlock>(question.Children[0]);
            var emphasis = Assert.IsInstanceOfType<Span>(questionText.Inlines.OfType<Span>().Single());
            Assert.AreEqual(FontWeights.Bold, emphasis.FontWeight);
            var code = questionText.Inlines.OfType<Run>()
                .Single(run => run.FontFamily.Source == "Consolas");
            Assert.AreEqual("a `tick` **plain** {{unknown}}", code.Text);
            StringAssert.Contains(new TextRange(questionText.ContentStart, questionText.ContentEnd).Text,
                "*literal* {{RADIO}}");
            var lines = question.Children.OfType<TextBlock>().ToArray();
            Assert.AreEqual("- literal list", new TextRange(lines[1].ContentStart, lines[1].ContentEnd).Text);
            Assert.AreEqual("• actual list", new TextRange(lines[2].ContentStart, lines[2].ContentEnd).Text);
            var instructions = Control<StackPanel>(prompt, "DeckInstructionsContent")
                .Children.OfType<TextBlock>().Single();
            Assert.AreEqual("{{unknown}} *literal*",
                new TextRange(instructions.ContentStart, instructions.ContentEnd).Text);
            var choiceGroup = Assert.IsInstanceOfType<StackPanel>(
                questionText.Inlines.OfType<InlineUIContainer>().Single().Child);
            var optionSurfaces = choiceGroup.Children.OfType<Border>().ToArray();
            var optionSelectors = optionSurfaces
                .Select(surface => ((StackPanel)surface.Child).Children.OfType<RadioButton>().Single())
                .ToArray();
            Assert.AreEqual("Premier", AutomationProperties.GetName(optionSelectors[0]));
            Assert.AreEqual("Deuxième", AutomationProperties.GetName(optionSelectors[1]));
            optionSelectors[1].IsChecked = true;

            var checkboxSurfaces = question.Children.OfType<Border>()
                .Where(surface => surface.Child is StackPanel).ToArray();
            var checkboxes = checkboxSurfaces
                .Select(surface =>
                {
                    var contentPanel = (StackPanel)surface.Child;
                    return (
                        Checkbox: contentPanel.Children.OfType<CheckBox>().Single(),
                        Status: contentPanel.Children.OfType<TextBlock>().Single());
                })
                .ToDictionary(item => AutomationProperties.GetName(item.Checkbox));
            checkboxes["Activer la fonction"].Checkbox.IsChecked = true;

            Control<Button>(prompt, "RevealAnswerButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.IsTrue(optionSelectors.All(selector => !selector.IsHitTestVisible));
            Assert.IsTrue(checkboxes.Values.All(item => !item.Checkbox.IsHitTestVisible));
            Assert.AreEqual(
                UiText.Get("DeckCorrectAnswerMissed", UiResources.CurrentLanguage),
                ((TextBlock)((StackPanel)optionSurfaces[0].Child).Children[1]).Text);
            Assert.AreEqual(
                UiText.Get("DeckIncorrectAnswer", UiResources.CurrentLanguage),
                ((TextBlock)((StackPanel)optionSurfaces[1].Child).Children[1]).Text);
            Assert.AreEqual(
                UiText.Get("DeckCorrectAnswer", UiResources.CurrentLanguage),
                checkboxes["Activer la fonction"].Status.Text);
            Assert.AreEqual(Visibility.Collapsed, checkboxes["Désactiver la fonction"].Status.Visibility);
            Assert.AreEqual(string.Empty, checkboxes["Désactiver la fonction"].Status.Text);
            Assert.AreEqual(Visibility.Visible, Control<Border>(prompt, "AnswerPanel").Visibility);
            Assert.AreEqual(Visibility.Visible, Control<FrameworkElement>(prompt, "ReviewActionsPanel").Visibility);
            Assert.AreEqual(Visibility.Collapsed, Control<Button>(prompt, "EditCardButton").Visibility);
            Assert.IsNull(prompt.RecordedOutcome);
            var generatedAnswer = string.Join(
                "\n",
                Control<StackPanel>(prompt, "DeckAnswerContent").Children
                    .OfType<TextBlock>()
                    .Skip(1)
                    .Select(block => block.Text));
            var radioAnswerIndex = generatedAnswer.IndexOf("RADIO: Premier", StringComparison.Ordinal);
            var checkboxAnswerIndex = generatedAnswer.IndexOf("Activer la fonction", StringComparison.Ordinal);
            Assert.IsGreaterThanOrEqualTo(0, radioAnswerIndex);
            Assert.IsGreaterThanOrEqualTo(0, checkboxAnswerIndex);
            Assert.IsLessThan(checkboxAnswerIndex, radioAnswerIndex, generatedAnswer);
            VerifyLegacyTextRendersLiterally(card);
            var records = ImportedPackage.FromDeckV2(new DeckV2(card.PackageId, "Deck", "fr", [content]))
                .CreateRecords("Deck", DateTimeOffset.UtcNow);
            Store.CreatePackage(records.Package, records.Cards, records.ImportedAt);
            var manager = new PackageQuestionsWindow(Store, records.Package, "fr");
            try
            {
                Control<ListBox>(manager, "PackageCardsList").SelectedIndex = 0;
                Assert.IsFalse(Control<Button>(manager, "EditCardButton").IsEnabled);
                StringAssert.Contains((string)Control<Button>(manager, "EditCardButton").ToolTip, "YAML");
            }
            finally
            {
                manager.Close();
            }
        }

        finally
        {
            prompt.CloseIfOpen();
        }
    }

    [WpfApplicationTestMethod]
    public void Library_CompiledDecksDoNotAutomaticallyLinkToSameNamedLocalPackages()
    {
        var local = CreatePackageData(1);
        Store.CreatePackage(local.Package, local.Cards, local.Package.CreatedAt);
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        VerifyLibrary_ViewsCardsDownloadsPackagesAndTracksDownloadedEntries();
    }

    private void VerifyLegacyTextRendersLiterally(CardRecord template)
    {
        const string text = "**plain** *text* {{unknown}} `tick` \\{{id}}";
        var source = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = "certif-buddy",
            schemaVersion = 1,
            title = "Legacy",
            cards = new[] { new { question = text + "\n- item\n1. item", answer = text } }
        });
        var converted = LegacyDeckConverter.Convert(source);
        var prompt = new ReviewPromptWindow(template with { DeckContent = converted.Cards[0] }, Store);
        try
        {
            var question = Control<StackPanel>(prompt, "DeckQuestionPanel")
                .Children.OfType<TextBlock>().ToArray();
            CollectionAssert.AreEqual(new[] { text, "- item", "1. item" },
                question.Select(block => new TextRange(block.ContentStart, block.ContentEnd).Text).ToArray());
            Assert.IsTrue(question.SelectMany(block => block.Inlines.Cast<Inline>())
                .All(inline => inline is Run && inline.FontFamily.Source != "Consolas"
                    && inline.FontWeight != FontWeights.Bold && inline.FontStyle != FontStyles.Italic));
            Control<Button>(prompt, "RevealAnswerButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var answer = Control<StackPanel>(prompt, "DeckAnswerContent")
                .Children.OfType<TextBlock>().Single();
            Assert.AreEqual(text, new TextRange(answer.ContentStart, answer.ContentEnd).Text);
        }
        finally
        {
            prompt.CloseIfOpen();
        }
    }

    private void VerifyQcmReviewPrompts(string packageId)
    {
        var single = Store.CreateCard(
            packageId,
            new CardContent("Combien font 2 + 2 ?", "", "Explication", null, [])
            {
                Type = CardType.Qcm,
                Choices = [new CardChoice("3", false), new CardChoice("4", true), new CardChoice("5", false)]
            },
            DateTimeOffset.UtcNow);
        var multiple = Store.CreateCard(
            packageId,
            new CardContent("Quels nombres sont pairs ?", "2 et 4 sont pairs.", null, null, [])
            {
                Type = CardType.Qcm,
                Choices =
                [
                    new CardChoice("1", false),
                    new CardChoice("2", true),
                    new CardChoice("3", false),
                    new CardChoice("4", true)
                ]
            },
            DateTimeOffset.UtcNow);

        try
        {
            VerifyQcmPrompt(
                single,
                selectedTexts: ["3"],
                expectedSelector: typeof(RadioButton),
                expectedStyles: ["QcmChoiceIncorrectSelectedStyle", "QcmChoiceCorrectMissedStyle", "QcmChoiceSurfaceStyle"],
                expectAnswerText: false);
            VerifyQcmPrompt(
                multiple,
                selectedTexts: ["2", "3"],
                expectedSelector: typeof(CheckBox),
                expectedStyles:
                [
                    "QcmChoiceSurfaceStyle",
                    "QcmChoiceCorrectSelectedStyle",
                    "QcmChoiceIncorrectSelectedStyle",
                    "QcmChoiceCorrectMissedStyle"
                ],
                expectAnswerText: true);
        }
        finally
        {
            Store.DeleteCard(packageId, single.Id);
            Store.DeleteCard(packageId, multiple.Id);
        }
    }

    private void VerifyQcmPrompt(
        CardRecord card,
        string[] selectedTexts,
        Type expectedSelector,
        string[] expectedStyles,
        bool expectAnswerText)
    {
        var prompt = new ReviewPromptWindow(card, Store);
        try
        {
            var choices = Control<StackPanel>(prompt, "QcmChoicesPanel").Children.Cast<Border>().ToArray();
            Assert.HasCount(card.Choices.Count, choices);
            var selectors = choices
                .Select(choice => ((StackPanel)choice.Child).Children.OfType<ToggleButton>().Single())
                .ToArray();
            Assert.IsTrue(selectors.All(selector => selector.GetType() == expectedSelector));
            for (var index = 0; index < selectors.Length; index++)
            {
                selectors[index].IsChecked = selectedTexts.Contains(card.Choices[index].Text);
            }

            Control<Button>(prompt, "RevealAnswerButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            for (var index = 0; index < choices.Length; index++)
            {
                Assert.AreSame(prompt.FindResource(expectedStyles[index]), choices[index].Style, card.Choices[index].Text);
                Assert.IsFalse(selectors[index].IsHitTestVisible, "The selection is frozen after the reveal.");
            }

            Assert.AreEqual(
                expectAnswerText ? Visibility.Visible : Visibility.Collapsed,
                Control<TextBlock>(prompt, "AnswerTextBlock").Visibility);
            Assert.AreEqual(Visibility.Visible, Control<FrameworkElement>(prompt, "ReviewActionsPanel").Visibility);
            Assert.IsNull(prompt.RecordedOutcome, "Only the self-assessment records a result.");
        }
        finally
        {
            prompt.CloseIfOpen();
        }
    }
}
