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

    [TestMethod]
    public void Get_SelfAssessmentDisclaimerDoesNotPredictExamSuccess()
    {
        StringAssert.Contains(
            UiText.Get("SelfAssessmentDisclaimer", "fr"),
            "autoévaluations");
        StringAssert.Contains(
            UiText.Get("SelfAssessmentDisclaimer", "fr"),
            "ne prédisent pas");
        StringAssert.Contains(
            UiText.Get("SelfAssessmentDisclaimer", "en"),
            "self-assessments");
        StringAssert.Contains(
            UiText.Get("SelfAssessmentDisclaimer", "en"),
            "do not predict");
    }

    [TestMethod]
    public void Catalog_DoesNotPromiseEncryptionBackupSynchronizationOrSecurity()
    {
        var forbiddenClaims = new System.Text.RegularExpressions.Regex(
            "chiffré|chiffrement|chiffrer|crypt|sauvegard|backup|backed up|synchronis|synchroniz|\\bsync|sécuris|secur|cloud|compte|account",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        foreach (var key in UiText.Keys.Where(key => key != "LocalDataNotice"))
        {
            foreach (var language in new[] { "fr", "en" })
            {
                var text = UiText.Get(key, language);
                Assert.IsFalse(
                    forbiddenClaims.IsMatch(text),
                    $"{key} ({language}) mentions a protection the MVP does not provide: {text}");
            }
        }
    }

    [TestMethod]
    public void LocalDataNotice_StatesLocalStorageLimitsExplicitly()
    {
        var french = UiText.Get("LocalDataNotice", "fr");
        var english = UiText.Get("LocalDataNotice", "en");

        StringAssert.Contains(french, "uniquement sur cet appareil");
        StringAssert.Contains(french, "n’est pas chiffrée");
        StringAssert.Contains(french, "ni sauvegardée ni synchronisée");
        StringAssert.Contains(french, "pas contre un administrateur");
        StringAssert.Contains(english, "only on this device");
        StringAssert.Contains(english, "not encrypted, backed up, or synchronized");
        StringAssert.Contains(english, "not against an administrator");
    }
}
