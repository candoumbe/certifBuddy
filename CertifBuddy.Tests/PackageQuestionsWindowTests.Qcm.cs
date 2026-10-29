using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using CertifBuddy.Core;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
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
            prompt.Close();
        }
    }
}
