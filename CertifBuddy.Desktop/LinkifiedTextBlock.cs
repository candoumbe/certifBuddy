using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Navigation;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

internal sealed class LinkifiedTextBlock : TextBlock
{
    private static readonly Regex LinkPattern = new(
        @"(?:https?://|www\.)[^\s<>]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static readonly DependencyProperty LinkifiedTextProperty =
        DependencyProperty.Register(
            nameof(LinkifiedText),
            typeof(string),
            typeof(LinkifiedTextBlock),
            new PropertyMetadata(string.Empty, OnTextChanged));

    public static readonly DependencyProperty PrefixProperty =
        DependencyProperty.Register(
            nameof(Prefix),
            typeof(string),
            typeof(LinkifiedTextBlock),
            new PropertyMetadata(string.Empty, OnTextChanged));

    public string LinkifiedText
    {
        get => (string)GetValue(LinkifiedTextProperty);
        set => SetValue(LinkifiedTextProperty, value);
    }

    public string Prefix
    {
        get => (string)GetValue(PrefixProperty);
        set => SetValue(PrefixProperty, value);
    }

    private static void OnTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((LinkifiedTextBlock)sender).RebuildInlines();

    private void RebuildInlines()
    {
        Inlines.Clear();
        if (!string.IsNullOrEmpty(Prefix))
        {
            Inlines.Add(new Run(Prefix));
        }

        AppendLinks(Inlines, LinkifiedText ?? string.Empty);
    }

    internal static void AppendLinks(InlineCollection inlines, string text)
    {
        var cursor = 0;
        foreach (Match match in LinkPattern.Matches(text))
        {
            var linkText = TrimTrailingPunctuation(match.Value);
            if (linkText.Length == 0)
            {
                continue;
            }

            var linkStart = match.Index;
            if (linkStart > cursor)
            {
                inlines.Add(new Run(text[cursor..linkStart]));
            }

            var uriText = linkText.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
                ? $"https://{linkText}"
                : linkText;
            if (Uri.TryCreate(uriText, UriKind.Absolute, out var uri)
                && IsSupportedScheme(uri))
            {
                var hyperlink = new Hyperlink(new Run(linkText))
                {
                    NavigateUri = uri
                };
                hyperlink.RequestNavigate += OpenLink;
                inlines.Add(hyperlink);
            }
            else
            {
                inlines.Add(new Run(linkText));
            }

            cursor = linkStart + linkText.Length;
        }

        if (cursor < text.Length)
        {
            inlines.Add(new Run(text[cursor..]));
        }
    }

    private static string TrimTrailingPunctuation(string value)
    {
        var end = value.Length;
        while (end > 0 && value[end - 1] is '.' or ',' or ';' or ':' or '!' or '?')
        {
            end--;
        }

        var link = value[..end];
        var parentheses = CountDelimiters(link, '(', ')');
        var brackets = CountDelimiters(link, '[', ']');
        var braces = CountDelimiters(link, '{', '}');
        while (end > 0)
        {
            switch (value[end - 1])
            {
                case ')' when parentheses.Closing > parentheses.Opening:
                    parentheses.Closing--;
                    end--;
                    break;
                case ']' when brackets.Closing > brackets.Opening:
                    brackets.Closing--;
                    end--;
                    break;
                case '}' when braces.Closing > braces.Opening:
                    braces.Closing--;
                    end--;
                    break;
                default:
                    return value[..end];
            }
        }

        return string.Empty;
    }

    private static (int Opening, int Closing) CountDelimiters(string value, char opening, char closing) =>
        (value.Count(character => character == opening), value.Count(character => character == closing));

    private static bool IsSupportedScheme(Uri uri) =>
        string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
        || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

    private static void OpenLink(object sender, RequestNavigateEventArgs e)
    {
        if (e.Uri is { IsAbsoluteUri: true } uri && IsSupportedScheme(uri))
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo(uri.AbsoluteUri)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception exception) when (exception is Win32Exception
                or InvalidOperationException
                or IOException
                or SecurityException)
            {
                var language = UiResources.CurrentLanguage;
                MessageBox.Show(
                    Window.GetWindow((DependencyObject)sender),
                    UiText.Format("ExternalLinkOpenFailedMessage", language, exception.Message),
                    UiText.Get("ExternalLinkOpenFailedTitle", language),
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        e.Handled = true;
    }
}
