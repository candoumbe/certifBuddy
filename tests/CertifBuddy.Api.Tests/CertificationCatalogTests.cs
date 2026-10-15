using CertifBuddy.Application.Catalog;
using CertifBuddy.Infrastructure.Catalog;

namespace CertifBuddy.Api.Tests;

public sealed class CertificationCatalogTests
{
    private readonly CertificationCatalog _catalog = new(new InMemoryCertificationRepository());

    [Fact]
    public void SearchWithoutFiltersReturnsTheEntireCatalogInStableOrder()
    {
        var results = _catalog.Search(null, null, null, null);

        Assert.Equal(6, results.Count);
        Assert.Equal(
            ["SAA-C03", "AZ-104", "AZ-204", "AZ-305", "AZ-900", "ITIL-4-FND"],
            results.Select(certification => certification.Code));
    }

    [Theory]
    [InlineData("az-104", "AZ-104")]
    [InlineData("administrator", "AZ-104")]
    [InlineData("aws", "SAA-C03")]
    public void SearchMatchesCodeTitleAndProviderWithoutCaseSensitivity(string search, string expectedCode)
    {
        var results = _catalog.Search(search, null, null, null);

        Assert.Equal([expectedCode], results.Select(certification => certification.Code));
    }

    [Fact]
    public void SearchAppliesProviderLanguageAndStatusFiltersTogether()
    {
        var results = _catalog.Search(null, "microsoft", "EN", "active");

        Assert.Equal(
            ["AZ-104", "AZ-204", "AZ-305", "AZ-900"],
            results.Select(certification => certification.Code));
        Assert.All(results, certification => Assert.Equal("Microsoft", certification.Provider));
    }

    [Fact]
    public void SearchReturnsNoResultsWhenProviderDoesNotMatch()
    {
        var results = _catalog.Search(null, "Unknown provider", null, null);

        Assert.Empty(results);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("fr", true)]
    [InlineData("EN", true)]
    [InlineData("de", false)]
    public void IsSupportedLanguageAcceptsOnlyFrenchOrEnglish(string? language, bool expected)
    {
        Assert.Equal(expected, CertificationCatalog.IsSupportedLanguage(language));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("active", true)]
    [InlineData("OUTDATED", true)]
    [InlineData("draft", false)]
    public void IsSupportedStatusAcceptsOnlyActiveOrOutdated(string? status, bool expected)
    {
        Assert.Equal(expected, CertificationCatalog.IsSupportedStatus(status));
    }
}
