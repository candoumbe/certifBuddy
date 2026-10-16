using CertifBuddy.Application.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace CertifBuddy.Api.Authentication;

public static class EntraAuthentication
{
    public const string MaintenancePolicy = "Maintenance";

    public static IServiceCollection AddEntraAuthentication(
        this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var environment = provider.GetRequiredService<IHostEnvironment>();
            var settings = new EntraAuthenticationOptions();
            configuration.GetSection("Entra").Bind(settings);
            var hasSettings = configuration.GetSection("Entra").GetChildren()
                .Any(section => !string.IsNullOrEmpty(section.Value) && section.Key != "RequiredScope");
            if (!settings.IsConfigured && (hasSettings || !environment.IsDevelopment()))
            {
                throw new InvalidOperationException(
                    "Configure Entra:TenantId, distinct ApiClientId and PortalClientId, and RequiredScope.");
            }
            if (settings.IsConfigured)
            {
                settings.TenantId = Guid.Parse(settings.TenantId).ToString("D");
                settings.ApiClientId = Guid.Parse(settings.ApiClientId).ToString("D");
                settings.PortalClientId = Guid.Parse(settings.PortalClientId).ToString("D");
            }
            return settings;
        });
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<EntraAuthenticationOptions>((options, settings) =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.SaveToken = false;
            if (settings.IsConfigured)
            {
                options.Authority = settings.Authority;
                options.Audience = settings.ApiClientId;
            }
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = settings.Authority,
                ValidateAudience = true,
                ValidAudience = settings.ApiClientId,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                RequireSignedTokens = true,
                ValidateIssuerSigningKey = true,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = "oid",
                RoleClaimType = "roles"
            };
            options.Events = new JwtBearerEvents
            {
                OnChallenge = async context =>
                {
                    context.HandleResponse();
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.Headers.WWWAuthenticate = "Bearer";
                    await WriteAccessErrorAsync(context.HttpContext, "authentication_required");
                },
                OnForbidden = context => WriteAccessErrorAsync(context.HttpContext, "account_not_admitted")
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
    EntraAuthenticationOptions settings,
    IUserAccountRepository accounts,
    IHttpContextAccessor httpContextAccessor) : AuthorizationHandler<AdmittedAccountRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, AdmittedAccountRequirement requirement)
    {
        if (!settings.IsConfigured || context.User.Identity?.IsAuthenticated != true
            || !string.Equals(context.User.FindFirst("tid")?.Value, settings.TenantId, StringComparison.OrdinalIgnoreCase)
            || context.User.FindFirst("ver")?.Value != "2.0"
            || context.User.FindFirst("acct")?.Value != "0"
            || !Guid.TryParseExact(context.User.FindFirst("oid")?.Value, "D", out var objectId)
            || objectId == Guid.Empty
            || !context.User.FindAll("scp")
                .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Contains(settings.RequiredScope, StringComparer.Ordinal))
        {
            return;
        }

        var userId = $"{Guid.Parse(settings.TenantId):D}:{objectId:D}";
        var cancellationToken = httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None;
        if (await accounts.IsActiveOrRegisterAsync(userId, cancellationToken))
        {
            context.Succeed(requirement);
        }
    }
}
