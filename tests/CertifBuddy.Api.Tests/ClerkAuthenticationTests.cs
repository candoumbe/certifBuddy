using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using CertifBuddy.Api.Authentication;
using CertifBuddy.Infrastructure.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace CertifBuddy.Api.Tests;

public sealed class ClerkAuthenticationTests(AuthenticationApiFactory factory)
    : IClassFixture<AuthenticationApiFactory>
{
    [Fact]
    public async Task ClerkJwksRetrieverLoadsSigningKeysForTheConfiguredIssuer()
    {
        using var rsa = RSA.Create(2048);
        var parameters = rsa.ExportParameters(false);
        var document = JsonSerializer.Serialize(new
        {
            keys = new[]
            {
                new
                {
                    kty = "RSA",
                    use = "sig",
                    kid = "clerk-signing-key",
                    alg = "RS256",
                    n = Base64UrlEncoder.Encode(parameters.Modulus!),
                    e = Base64UrlEncoder.Encode(parameters.Exponent!)
                }
            }
        });
        var retriever = new StaticDocumentRetriever(document);
        var jwksUri = $"{AuthenticationApiFactory.Issuer}/.well-known/jwks.json";

        var configuration = await new ClerkJwksConfigurationRetriever(AuthenticationApiFactory.Issuer)
            .GetConfigurationAsync(jwksUri, retriever, CancellationToken.None);

        Assert.Equal(AuthenticationApiFactory.Issuer, configuration.Issuer);
        Assert.Equal(jwksUri, retriever.RequestedAddress);
        Assert.Equal("clerk-signing-key", Assert.Single(configuration.SigningKeys).KeyId);
    }

    [Fact]
    public async Task ClerkJwksRetrieverRejectsDocumentsWithoutSigningKeys()
    {
        var retriever = new StaticDocumentRetriever("""{"keys":[]}""");
        var authenticator = new ClerkJwksConfigurationRetriever(AuthenticationApiFactory.Issuer);

        await Assert.ThrowsAsync<InvalidOperationException>(() => authenticator.GetConfigurationAsync(
            $"{AuthenticationApiFactory.Issuer}/.well-known/jwks.json",
            retriever,
            CancellationToken.None));
    }

    [Theory]
    [InlineData("/api/certifications")]
    [InlineData("/api/me/profile")]
    [InlineData("/api/me/decks")]
    [InlineData("/api/me/decks/import")]
    [InlineData("/api/me/decks/import/tabular/preview")]
    [InlineData("/api/me/decks/import/tabular")]
    public async Task DemoHeaderDoesNotAuthenticate(string path)
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Demo-User-ID", "victim");
        using var response = path.Contains("/import", StringComparison.Ordinal)
            ? await client.PostAsJsonAsync(path, new { })
            : await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("expired", 401)]
    [InlineData("future", 401)]
    [InlineData("issuer", 401)]
    [InlineData("audience", 401)]
    [InlineData("signature", 401)]
    [InlineData("unsigned", 401)]
    [InlineData("authorized-party", 401)]
    [InlineData("missing-sub", 403)]
    [InlineData("invalid-sub", 403)]
    public async Task InvalidOrIneligibleTokensAreRejected(string variation, int expectedStatus)
    {
        var subject = Guid.NewGuid();
        using var client = factory.AuthenticatedClient(subject, variation);
        using var response = await client.GetAsync("/api/me/profile");
        Assert.Equal((HttpStatusCode)expectedStatus, response.StatusCode);
        Assert.DoesNotContain(client.DefaultRequestHeaders.Authorization!.Parameter!, await response.Content.ReadAsStringAsync());
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<UserDataContext>();
        Assert.False(await database.UserAccounts.AnyAsync(account =>
            account.UserId == AuthenticationApiFactory.UserId(subject)));
    }

    [Fact]
    public async Task AdmittedUserIsRegisteredOnceAndRequestIdentityCannotChangeIt()
    {
        var subject = Guid.NewGuid();
        using var client = factory.AuthenticatedClient(subject);
        client.DefaultRequestHeaders.Add("X-Demo-User-ID", "another-user");
        using var first = await client.GetAsync("/api/me/profile?userId=another-user");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var profile = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(AuthenticationApiFactory.UserId(subject), profile.GetProperty("userId").GetString());
        using var second = await client.GetAsync("/api/me/profile");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<UserDataContext>();
        Assert.Equal(1, await database.UserAccounts.CountAsync(account =>
            account.UserId == AuthenticationApiFactory.UserId(subject)));
    }

    [Fact]
    public async Task DisabledAccountIsDeniedOnTheNextRequestEvenWithMaintenanceRole()
    {
        var subject = Guid.NewGuid();
        using var client = factory.AuthenticatedClient(subject, maintenance: true);
        using var first = await client.GetAsync("/api/me/profile");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<UserDataContext>();
            var account = await database.UserAccounts.SingleAsync(item =>
                item.UserId == AuthenticationApiFactory.UserId(subject));
            account.Disable();
            await database.SaveChangesAsync();
        }
        using var next = await client.GetAsync("/api/me/profile");
        Assert.Equal(HttpStatusCode.Forbidden, next.StatusCode);
        using var catalog = await client.GetAsync("/api/certifications");
        Assert.Equal(HttpStatusCode.Forbidden, catalog.StatusCode);
    }

    [Fact]
    public async Task MaintenancePolicyRequiresRoleAndDoesNotReplaceAdmission()
    {
        using var scope = factory.Services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var member = factory.Principal(Guid.NewGuid(), maintenance: false);
        Assert.False((await authorization.AuthorizeAsync(member, null, ClerkAuthentication.MaintenancePolicy)).Succeeded);
        var maintainer = factory.Principal(Guid.NewGuid(), maintenance: true);
        Assert.True((await authorization.AuthorizeAsync(maintainer, null, ClerkAuthentication.MaintenancePolicy)).Succeeded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OtherAccountsCannotReadConfirmExportOrDeleteOwnersDeck(bool maintenance)
    {
        using var owner = factory.AuthenticatedClient(Guid.NewGuid());
        using var other = factory.AuthenticatedClient(Guid.NewGuid(), maintenance: maintenance);
        using var third = factory.AuthenticatedClient(Guid.NewGuid());
        using var import = await owner.PostAsJsonAsync("/api/me/decks/import", new
        {
            format = "certif-buddy", schemaVersion = 1, title = "Private authentication test",
            cards = new[] { new
            {
                type = "basic", front = "Private question", back = "Private answer",
                choices = Array.Empty<object>(), correctChoiceIds = Array.Empty<string>(),
                explanation = (string?)null, language = "en", tags = Array.Empty<string>(),
                provenance = (object?)null
            }}
        });
        Assert.Equal(HttpStatusCode.Created, import.StatusCode);
        var deck = await import.Content.ReadFromJsonAsync<JsonElement>();
        var deckId = deck.GetProperty("id").GetGuid();
        var cardId = deck.GetProperty("cards")[0].GetProperty("id").GetGuid();

        foreach (var reader in new[] { other, third })
        {
            using var list = await reader.GetAsync($"/api/me/decks?userId={deckId}");
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            Assert.Empty(await list.Content.ReadFromJsonAsync<JsonElement[]>()
                ?? throw new InvalidOperationException("Missing deck list."));
            using var get = await reader.GetAsync($"/api/me/decks/{deckId}");
            Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
            using var confirm = await reader.PostAsJsonAsync($"/api/me/decks/{deckId}/confirm",
                new { approvedCardIds = new[] { cardId }, excludedCardIds = Array.Empty<Guid>() });
            Assert.Equal(HttpStatusCode.NotFound, confirm.StatusCode);
            using var export = await reader.GetAsync($"/api/me/decks/{deckId}/export");
            Assert.Equal(HttpStatusCode.NotFound, export.StatusCode);
            using var delete = await reader.DeleteAsync($"/api/me/decks/{deckId}");
            Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        }

        using var ownerConfirm = await owner.PostAsJsonAsync($"/api/me/decks/{deckId}/confirm",
            new { approvedCardIds = new[] { cardId }, excludedCardIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.OK, ownerConfirm.StatusCode);
        using var ownerExport = await owner.GetAsync($"/api/me/decks/{deckId}/export");
        Assert.Equal(HttpStatusCode.OK, ownerExport.StatusCode);
        Assert.Contains("Private answer", await ownerExport.Content.ReadAsStringAsync());
        using var otherConfirmedExport = await other.GetAsync($"/api/me/decks/{deckId}/export");
        Assert.Equal(HttpStatusCode.NotFound, otherConfirmedExport.StatusCode);
    }

    [Fact]
    public async Task ProfileUpdatesAreScopedToAuthenticatedObject()
    {
        using var owner = factory.AuthenticatedClient(Guid.NewGuid());
        using var other = factory.AuthenticatedClient(Guid.NewGuid());
        using var updated = await owner.PutAsJsonAsync("/api/me/profile", new { displayName = "Owner", uiLanguage = "fr" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var ownerProfile = await updated.Content.ReadFromJsonAsync<JsonElement>();
        using var otherUpdate = await other.PutAsJsonAsync(
            $"/api/me/profile?userId={ownerProfile.GetProperty("userId").GetString()}",
            new { displayName = "Different user", uiLanguage = "en" });
        Assert.Equal(HttpStatusCode.OK, otherUpdate.StatusCode);
        using var unchanged = await owner.GetAsync("/api/me/profile");
        var profile = await unchanged.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Owner", profile.GetProperty("displayName").GetString());
        Assert.Equal("fr", profile.GetProperty("uiLanguage").GetString());
    }

    [Fact]
    public async Task ConcurrentFirstRequestsRegisterOnlyOneAccount()
    {
        var subject = Guid.NewGuid();
        using var client = factory.AuthenticatedClient(subject);
        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => client.GetAsync("/api/certifications")));
        foreach (var response in responses)
        {
            using (response)
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }
        }
        using var scope = factory.Services.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<UserDataContext>()
            .UserAccounts.CountAsync(item => item.UserId == AuthenticationApiFactory.UserId(subject)));
    }

    [Fact]
    public async Task MissingConfigurationFailsClosedInDevelopment()
    {
        await using var unconfigured = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Clerk:Issuer"] = "",
                    ["Clerk:PublishableKey"] = "",
                    ["Clerk:Audience"] = "",
                    ["Clerk:JwtTemplate"] = "",
                    ["Clerk:AuthorizedParties"] = ""
                })));
        using var client = unconfigured.CreateClient();
        using var response = await client.GetAsync("/api/auth/config");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var decks = await client.GetAsync("/api/me/decks");
        Assert.Equal(HttpStatusCode.Unauthorized, decks.StatusCode);
    }

    [Fact]
    public void MissingConfigurationPreventsProductionStartup()
    {
        using var unconfigured = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Clerk:Issuer"] = "",
                    ["Clerk:PublishableKey"] = "",
                    ["Clerk:Audience"] = "",
                    ["Clerk:JwtTemplate"] = "",
                    ["Clerk:AuthorizedParties"] = ""
                }));
        });
        var error = Assert.Throws<InvalidOperationException>(() => unconfigured.CreateClient());
        Assert.Contains("Configure Clerk", error.Message);
    }

    [Theory]
    [InlineData("Clerk:Issuer", "http://issuer.invalid")]
    [InlineData("Clerk:PublishableKey", "sk_test_do-not-use-secret-key")]
    [InlineData("Clerk:Audience", "invalid audience")]
    [InlineData("Clerk:JwtTemplate", "template name with spaces")]
    [InlineData("Clerk:AuthorizedParties", "https://portal.invalid/untrusted-path")]
    public void InvalidConfigurationNeverFallsBackToDemoIdentity(string key, string value)
    {
        using var invalid = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { [key] = value })));
        var error = Assert.Throws<InvalidOperationException>(() => invalid.CreateClient());
        Assert.Contains("Configure Clerk", error.Message);
    }

    [Fact]
    public async Task AuthenticationErrorsUseStableCodesAndRequestedLanguage()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr-FR");
        using var response = await client.GetAsync("/api/me/profile");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("authentication_required", body.GetProperty("code").GetString());
        Assert.Equal("Authentification requise.", body.GetProperty("message").GetString());
        Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
    }

    [Fact]
    public async Task PublicConfigurationContainsOnlyPublicIdentifiers()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/auth/config");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var config = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(["publishableKey", "jwtTemplate"],
            config.EnumerateObject().Select(property => property.Name));
        Assert.Equal(AuthenticationApiFactory.PublishableKey,
            config.GetProperty("publishableKey").GetString());
        Assert.Equal(AuthenticationApiFactory.Audience, config.GetProperty("jwtTemplate").GetString());
        using var health = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }
}

public sealed class AuthenticationApiFactory : WebApplicationFactory<Program>
{
    public const string Issuer = "https://certif-buddy.clerk.accounts.dev";
    public const string PortalOrigin = "http://localhost:5173";
    public const string Audience = "certif-buddy-api";
    public const string PublishableKey = "pk_test_Y2xlcmsuZXhhbXBsZS5jb20";
    private readonly RSA signingRsa = RSA.Create(2048);
    private readonly RSA untrustedRsa = RSA.Create(2048);
    private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"certifbuddy-auth-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Clerk:Issuer"] = Issuer,
                ["Clerk:PublishableKey"] = PublishableKey,
                ["Clerk:Audience"] = Audience,
                ["Clerk:JwtTemplate"] = Audience,
                ["Clerk:AuthorizedParties"] = PortalOrigin,
                ["ConnectionStrings:UserData"] = $"Data Source={databasePath};Pooling=False",
                ["Logging:LogLevel:Default"] = "Warning"
            }));
        builder.ConfigureServices(services => services.PostConfigure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(new RsaSecurityKey(signingRsa) { KeyId = "test-signing-key" });
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            }));
    }

    public HttpClient AuthenticatedClient(Guid subject, string variation = "", bool maintenance = false)
    {
        var client = CreateClient();
        var claims = Principal(subject, maintenance).Claims.ToList();
        if (variation == "authorized-party") claims.Replace("azp", "https://untrusted.invalid");
        if (variation == "missing-sub") claims.RemoveAll(claim => claim.Type == "sub");
        if (variation == "invalid-sub") claims.Replace("sub", "not-a-clerk-user-id");
        var now = DateTime.UtcNow;
        var key = new RsaSecurityKey(variation == "signature" ? untrustedRsa : signingRsa) { KeyId = "test-signing-key" };
        var token = new JwtSecurityToken(
            issuer: variation == "issuer" ? "https://untrusted.invalid" : Issuer,
            audience: variation == "audience" ? "another-api" : Audience,
            claims: claims,
            notBefore: variation == "future" ? now.AddMinutes(10) : now.AddHours(-2),
            expires: variation == "expired" ? now.AddHours(-1) : now.AddHours(1),
            signingCredentials: variation == "unsigned" ? null : new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    public ClaimsPrincipal Principal(Guid subject, bool maintenance)
    {
        var claims = new List<Claim>
        {
            new("sub", UserSubject(subject)), new("azp", PortalOrigin)
        };
        if (maintenance) claims.Add(new Claim("roles", "Maintenance"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test", "sub", "roles"));
    }

    public static string UserSubject(Guid subject) => $"user_{subject:D}";
    public static string UserId(Guid subject) => $"clerk:{UserSubject(subject)}";

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            signingRsa.Dispose();
            untrustedRsa.Dispose();
            File.Delete(databasePath);
            File.Delete(databasePath + "-wal");
            File.Delete(databasePath + "-shm");
        }
    }
}

internal sealed class StaticDocumentRetriever(string document) : IDocumentRetriever
{
    public string? RequestedAddress { get; private set; }

    public Task<string> GetDocumentAsync(string address, CancellationToken cancel)
    {
        RequestedAddress = address;
        return Task.FromResult(document);
    }
}

internal static class TestClaimExtensions
{
    public static void Replace(this List<Claim> claims, string type, string value)
    {
        claims.RemoveAll(claim => claim.Type == type);
        claims.Add(new Claim(type, value));
    }
}
