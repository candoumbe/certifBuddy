using CertifBuddy.Application.Catalog;
using CertifBuddy.Infrastructure.Catalog;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<ICertificationRepository, InMemoryCertificationRepository>();
builder.Services.AddSingleton<CertificationCatalog>();

var app = builder.Build();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/api/certifications", GetCertifications);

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
