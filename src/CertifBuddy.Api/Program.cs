using CertifBuddy.Application.Catalog;
using CertifBuddy.Application.UserCollections;
using CertifBuddy.Application.Users;
using CertifBuddy.Api.Users;
using CertifBuddy.Infrastructure.Catalog;
using CertifBuddy.Infrastructure.Users;
using Microsoft.EntityFrameworkCore;
using CertifBuddy.Api.Authentication;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<ICertificationRepository, InMemoryCertificationRepository>();
builder.Services.AddSingleton<CertificationCatalog>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddEntraAuthentication();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<UserDataContext>(options =>
{
    var defaultDatabasePath = Path.Combine(builder.Environment.ContentRootPath, "certifbuddy-userdata.db");
    var connectionString = builder.Configuration.GetConnectionString("UserData")
        ?? $"Data Source={defaultDatabasePath}";
    options.UseSqlite(connectionString);
});
builder.Services.AddScoped<IUserProfileRepository, SqlUserProfileRepository>();
builder.Services.AddScoped<UserProfileService>();
builder.Services.AddScoped<IPersonalDeckRepository, SqlPersonalDeckRepository>();
builder.Services.AddScoped<DeckJsonV1Parser>();
builder.Services.AddScoped<TabularSourceReader>();
builder.Services.AddScoped<TabularDeckImportService>();
builder.Services.AddScoped<UserDeckService>();
builder.Services.AddScoped<IUserAccountRepository, SqlUserAccountRepository>();
builder.Services.AddScoped<ICurrentUser, AuthenticatedCurrentUser>();

var app = builder.Build();
_ = app.Services.GetRequiredService<EntraAuthenticationOptions>();

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var userDataContext = scope.ServiceProvider.GetRequiredService<UserDataContext>();
    await userDataContext.Database.MigrateAsync();
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.Headers.CacheControl = "no-store";
    }
    await next(context);
});
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapGet("/api/auth/config", (EntraAuthenticationOptions options) =>
    options.IsConfigured
        ? Results.Ok(new { options.TenantId, clientId = options.PortalClientId, options.Authority, options.ApiScope })
        : Results.Json(new { code = "authentication_not_configured" }, statusCode: 503))
    .AllowAnonymous();

app.MapGet("/api/certifications", GetCertifications);
app.MapUserProfileEndpoints();
app.MapUserDeckEndpoints();

app.Run();

static IResult GetCertifications(
    string? search,
    string? provider,
    string? language,
    string? status,
    CertificationCatalog catalog)
{
    if (!CertificationCatalog.IsSupportedLanguage(language))
    {
        return Results.BadRequest(new
        {
            code = "invalid_language",
            message = "Language must be 'fr' or 'en'."
        });
    }

    if (!CertificationCatalog.IsSupportedStatus(status))
    {
        return Results.BadRequest(new
        {
            code = "invalid_status",
            message = "Status must be 'active' or 'outdated'."
        });
    }

    return Results.Ok(catalog.Search(search, provider, language, status));
}

public partial class Program;
