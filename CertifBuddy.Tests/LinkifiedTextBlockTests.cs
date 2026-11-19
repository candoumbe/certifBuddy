using System.Windows.Documents;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LinkifiedTextBlockTests
{
    [STATestMethod]
    public void LinkifiedText_ConvertsHttpAndWwwLinksAndPreservesSurroundingText()
    {
        var textBlock = new LinkifiedTextBlock
        {
            Prefix = "Détails : ",
            LinkifiedText = "Consultez https://example.com/info, puis www.example.org."
        };

        var links = textBlock.Inlines.OfType<Hyperlink>().ToArray();

        Assert.HasCount(2, links);
        Assert.AreEqual("https://example.com/info", links[0].NavigateUri!.AbsoluteUri);
        Assert.AreEqual("https://www.example.org/", links[1].NavigateUri!.AbsoluteUri);
        Assert.AreEqual(
            "Détails : Consultez https://example.com/info, puis www.example.org.",
            string.Concat(textBlock.Inlines.Select(GetInlineText)));
        Assert.IsFalse(textBlock.Inlines.OfType<Hyperlink>()
            .Any(link => link.NavigateUri?.Scheme is not ("http" or "https")));
    }

    [STATestMethod]
    public void LinkifiedText_DoesNotTurnUnsupportedSchemesIntoHyperlinks()
    {
        var textBlock = new LinkifiedTextBlock
        {
            LinkifiedText = "javascript://example.com and https://example.com"
        };

        var link = Assert.ContainsSingle(textBlock.Inlines.OfType<Hyperlink>());

        Assert.AreEqual("https", link.NavigateUri!.Scheme);
        Assert.AreEqual(
            "javascript://example.com and https://example.com",
            string.Concat(textBlock.Inlines.Select(GetInlineText)));
    }

    [TestMethod]
    [DataRow("certifbuddy-test://example.invalid", UriKind.Absolute, DisplayName = "Unsupported absolute link")]
    [DataRow("certifbuddy-test-relative", UriKind.Relative, DisplayName = "Relative link")]
    public void ExternalBrowser_OpenRejectsNonWebUris(string link, UriKind kind)
    {
        var uri = new Uri(link, kind);

        var error = Assert.ThrowsExactly<ArgumentException>(() => ExternalBrowser.Open(uri));

        Assert.AreEqual("uri", error.ParamName);
    }

    private static string GetInlineText(Inline inline) =>
        inline switch
        {
            Run run => run.Text,
            Hyperlink hyperlink => string.Concat(hyperlink.Inlines.OfType<Run>().Select(run => run.Text)),
            _ => throw new AssertFailedException($"Unexpected inline type: {inline.GetType().Name}")
        };
}
