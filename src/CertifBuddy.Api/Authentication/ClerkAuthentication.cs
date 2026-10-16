using CertifBuddy.Application.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace CertifBuddy.Api.Authentication;

public static class ClerkAuthentication
{
    public const string MaintenancePolicy = "Maintenance";

    public static IServiceCollection AddClerkAuthentication(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var environment = provider.GetRequiredService<IHostEnvironment>();
            var settings = new ClerkAuthenticationOptions();
            configuration.GetSection("Clerk").Bind(settings);
            var hasSettings = configuration.GetSection("Clerk").GetChildren()
                .Any(section => !string.IsNullOrWhiteSpace(section.Value));
            if (!settings.IsConfigured && (hasSettings || !environment.IsDevelopment()))
            {
                throw new InvalidOperationException(
                    "Configure Clerk:Issuer, PublishableKey, Audience, JwtTemplate and AuthorizedParties.");
            }

            if (settings.IsConfigured)
            {
                settings.Issuer = new Uri(settings.Issuer).GetLeftPart(UriPartial.Authority);
                settings.AuthorizedParties = string.Join(
                    ',',
                    settings.GetAuthorizedParties().Order(StringComparer.OrdinalIgnoreCase));
            }

            return settings;
        });
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<ClerkAuthenticationOptions>((options, settings) =>
            {
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.SaveToken = false;
                if (settings.IsConfigured)
                {
                    options.ConfigurationManager =
                        new ConfigurationManager<OpenIdConnectConfiguration>(
                            settings.JwksUri,
                            new ClerkJwksConfigurationRetriever(settings.Issuer),
                            new HttpDocumentRetriever { RequireHttps = true });
                    options.RefreshOnIssuerKeyNotFound = true;
                }

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = "roles"
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        if (!settings.IsAuthorizedParty(context.Principal?.FindFirst("azp")?.Value))
                        {
                            context.Fail("The token's authorized party is not allowed.");
                        }

                        return Task.CompletedTask;
                    },
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        context.Response.Headers.WWWAuthenticate = "Bearer";
                        await WriteAccessErrorAsync(context.HttpContext, "authentication_required");
                    },
                    OnForbidden = context =>
                        WriteAccessErrorAsync(context.HttpContext, "account_not_admitted")
                };
            });
        services.AddScoped<IAuthorizationHandler, AdmittedAccountHandler>();
        services.AddAuthorization(options =>
        {
            var admitted = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new AdmittedAccountRequirement())
                .Build();
            options.DefaultPolicy = admitted;
            options.FallbackPolicy = admitted;
            options.AddPolicy(MaintenancePolicy, new AuthorizationPolicyBuilder(admitted)
                .RequireRole("Maintenance").Build());
        });
        return services;
    }

    private static Task WriteAccessErrorAsync(HttpContext context, string code)
    {
        var french = context.Request.Headers.AcceptLanguage.ToString()
            .StartsWith("fr", StringComparison.OrdinalIgnoreCase);
        var message = code == "authentication_required"
            ? french ? "Authentification requise." : "Authentication is required."
            : french ? "Ce compte n'est pas admis." : "This account is not admitted.";
        return context.Response.WriteAsJsonAsync(new { code, message }, context.RequestAborted);
    }
}

public sealed class AdmittedAccountRequirement : IAuthorizationRequirement;

public sealed class AdmittedAccountHandler(
    ClerkAuthenticationOptions settings,
    IUserAccountRepository accounts,
    IHttpContextAccessor httpContextAccessor) : AuthorizationHandler<AdmittedAccountRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, AdmittedAccountRequirement requirement)
    {
        var subject = context.User.FindFirst("sub")?.Value;
        if (!settings.IsConfigured
            || context.User.Identity?.IsAuthenticated != true
            || !ClerkAuthenticationOptions.IsValidSubject(subject))
        {
            return;
        }

        var cancellationToken = httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None;
        if (await accounts.IsActiveOrRegisterAsync($"clerk:{subject}", cancellationToken))
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class ClerkJwksConfigurationRetriever(string issuer)
    : IConfigurationRetriever<OpenIdConnectConfiguration>
{
    public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
        string address, IDocumentRetriever documentRetriever, CancellationToken cancellationToken)
    {
        var document = await documentRetriever.GetDocumentAsync(address, cancellationToken);
        var keySet = new JsonWebKeySet(document);
        var configuration = new OpenIdConnectConfiguration { Issuer = issuer };
        foreach (var key in keySet.GetSigningKeys())
        {
            configuration.SigningKeys.Add(key);
        }

        if (configuration.SigningKeys.Count == 0)
        {
            throw new InvalidOperationException("Clerk JWKS did not contain signing keys.");
        }

        return configuration;
    }
}
