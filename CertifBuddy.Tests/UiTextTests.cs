using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class UiTextTests
{
    [TestMethod]
    public void Get_EveryCatalogEntryHasFrenchAndEnglishText()
    {
        foreach (var key in UiText.Keys)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(UiText.Get(key, "fr")), $"French text is missing for {key}.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(UiText.Get(key, "en")), $"English text is missing for {key}.");
        }
    }

    [TestMethod]
    public void Get_RejectsUnsupportedLanguages()
    {
        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => UiText.Get("Brand", "de"));

        Assert.AreEqual("language", exception.ParamName);
    }
}
