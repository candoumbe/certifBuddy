using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CertifBuddy.Application.UserCollections;
using CertifBuddy.Application.Users;
using CertifBuddy.Domain.UserCollections;
using Microsoft.AspNetCore.Mvc;

namespace CertifBuddy.Api.Users;

public static class UserDeckEndpoints
{
    private const long MaximumImportBytes = 20 * 1024 * 1024;
    private const long MaximumMultipartRequestBytes = MaximumImportBytes + 1024 * 1024;
    private static readonly JsonSerializerOptions MappingJsonOptions = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 8,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static IEndpointRouteBuilder MapUserDeckEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/me").RequireAuthorization();
        group.MapPost("/decks/import", ImportAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaximumImportBytes));
        group.MapPost("/decks/import/tabular/preview", PreviewTabularAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaximumMultipartRequestBytes));
        group.MapPost("/decks/import/tabular", ImportTabularAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaximumMultipartRequestBytes));
        group.MapGet("/decks", ListAsync);
        group.MapGet("/decks/{deckId:guid}", GetAsync);
        group.MapPost("/decks/{deckId:guid}/confirm", ConfirmAsync);
        group.MapGet("/decks/{deckId:guid}/export", ExportAsync);
        group.MapDelete("/decks/{deckId:guid}", DeleteAsync);
        return endpoints;
    }

    private static async Task<IResult> ImportAsync(
        HttpRequest request,
        ICurrentUser currentUser,
        UserDeckService deckService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        if (!HasJsonContentType(request))
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(
                request.Body,
                new JsonDocumentOptions { MaxDepth = 64 },
                cancellationToken);
        }
        catch (JsonException)
        {
            return Results.BadRequest(new
            {
                code = "invalid_json",
                message = "The request body must contain valid JSON."
            });
        }

        using (document)
        {
            var result = await deckService.ImportAsync(
                document.RootElement,
                currentUser.UserId,
                cancellationToken);
            if (!result.IsValid)
            {
                return Results.BadRequest(new
                {
                    code = "invalid_deck",
                    errors = result.Errors
                });
            }

            var deck = result.Deck!;
            return Results.Created($"/api/me/decks/{deck.Id}", DeckResponse.From(deck));
        }
    }

    private static async Task<IResult> ListAsync(
        ICurrentUser currentUser,
        UserDeckService deckService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        var decks = await deckService.ListAsync(currentUser.UserId, cancellationToken);
        return Results.Ok(decks.Select(DeckSummaryResponse.From));
    }

    private static async Task<IResult> PreviewTabularAsync(
        HttpRequest request,
        ICurrentUser currentUser,
        UserDeckService deckService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        if (!IsMultipartForm(request))
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        var form = await ReadFormAsync(request, cancellationToken);
        if (form is null)
        {
            return Results.BadRequest(new { code = "invalid_multipart", message = "The multipart form data is invalid." });
        }

        if (!TryReadFormOptions(form, out var options, out var error))
        {
            return Results.BadRequest(new { code = "invalid_tabular_request", message = error });
        }

        var file = form.Files.GetFile("file");
        if (form.Files.Count != 1 || file is null || file.Length == 0)
        {
            return Results.BadRequest(new { code = "file_required", message = "Provide exactly one non-empty file field." });
        }

        if (file.Length > MaximumImportBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        await using var stream = file.OpenReadStream();
        var preview = await deckService.PreviewTabularAsync(stream, file.FileName, options, cancellationToken);
        return Results.Ok(preview);
    }

    private static async Task<IResult> ImportTabularAsync(
        HttpRequest request,
        ICurrentUser currentUser,
        UserDeckService deckService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        if (!IsMultipartForm(request))
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        var form = await ReadFormAsync(request, cancellationToken);
        if (form is null)
        {
            return Results.BadRequest(new { code = "invalid_multipart", message = "The multipart form data is invalid." });
        }

        if (!TryReadFormOptions(form, out var options, out var error))
        {
            return Results.BadRequest(new { code = "invalid_tabular_request", message = error });
        }

        var file = form.Files.GetFile("file");
        if (form.Files.Count != 1 || file is null || file.Length == 0)
        {
            return Results.BadRequest(new { code = "file_required", message = "Provide exactly one non-empty file field." });
        }

        if (file.Length > MaximumImportBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var title = form["title"].ToString();
        if (string.IsNullOrWhiteSpace(title))
        {
            return Results.BadRequest(new { code = "title_required", message = "Provide a deck title." });
        }

        if (!TryReadMapping(form["mapping"].ToString(), out var mapping, out error))
        {
            return Results.BadRequest(new { code = "invalid_mapping", message = error });
        }

        await using var stream = file.OpenReadStream();
        var result = await deckService.ImportTabularAsync(
            stream,
            file.FileName,
            currentUser.UserId,
            title,
            options,
            mapping!,
            cancellationToken);
        if (!result.IsValid)
        {
            return Results.BadRequest(new { code = "invalid_tabular_import", errors = result.Errors });
        }

        var deck = result.Deck!;
        return Results.Created($"/api/me/decks/{deck.Id}", DeckResponse.From(deck));
    }

    private static async Task<IFormCollection?> ReadFormAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static bool TryReadFormOptions(
        IFormCollection form,
        out TabularImportOptions options,
        out string? error)
    {
        error = null;
        char? delimiter = null;
        var delimiterValue = form["delimiter"].ToString();
        if (!string.IsNullOrEmpty(delimiterValue))
        {
            if (delimiterValue.Length != 1)
            {
                options = new TabularImportOptions();
                error = "delimiter must be a single character.";
                return false;
            }

            delimiter = delimiterValue[0];
        }

        var headerRowValue = form["headerRowNumber"].ToString();
        var headerRowNumber = 1;
        if (!string.IsNullOrWhiteSpace(headerRowValue)
            && (!int.TryParse(headerRowValue, NumberStyles.None, CultureInfo.InvariantCulture, out headerRowNumber)
                || headerRowNumber < 1))
        {
            options = new TabularImportOptions();
            error = "headerRowNumber must be a positive integer.";
            return false;
        }

        var sheetName = form["sheetName"].ToString();
        options = new TabularImportOptions(
            delimiter,
            string.IsNullOrWhiteSpace(sheetName) ? null : sheetName,
            headerRowNumber);
        return true;
    }

    private static bool TryReadMapping(
        string? mappingJson,
        out TabularDeckColumnMapping? mapping,
        out string? error)
    {
        mapping = null;
        error = null;
        if (string.IsNullOrWhiteSpace(mappingJson))
        {
            error = "Provide a JSON mapping object.";
            return false;
        }

        try
        {
            mapping = JsonSerializer.Deserialize<TabularDeckColumnMapping>(mappingJson, MappingJsonOptions);
            if (mapping is null)
            {
                error = "The mapping must be a JSON object.";
                return false;
            }

            return true;
        }
        catch (JsonException)
        {
            error = "The mapping must be valid JSON containing only supported mapping fields.";
            return false;
        }
    }

    private static bool IsMultipartForm(HttpRequest request) =>
        MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType)
        && string.Equals(contentType.MediaType, "multipart/form-data", StringComparison.OrdinalIgnoreCase);

    private static async Task<IResult> GetAsync(
        Guid deckId,
        ICurrentUser currentUser,
        UserDeckService deckService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        var deck = await deckService.GetAsync(currentUser.UserId, deckId, cancellationToken);
        return deck is null
            ? Results.NotFound()
            : Results.Ok(DeckResponse.From(deck));
    }

    private static async Task<IResult> ConfirmAsync(
        Guid deckId,
        [FromBody] ConfirmDeckRequest request,
        ICurrentUser currentUser,
        UserDeckService deckService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        if (request.ApprovedCardIds is null || request.ExcludedCardIds is null)
        {
            return Results.BadRequest(new { code = "invalid_card_selection" });
        }

        var result = await deckService.ConfirmAsync(
            currentUser.UserId,
            deckId,
            request.ApprovedCardIds,
            request.ExcludedCardIds,
            cancellationToken);
        if (result is null)
        {
            return Results.NotFound();
        }

        if (!result.Succeeded)
        {
            var statusCode = result.ErrorCode == "deck_not_draft"
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest;
            return Results.Json(
                new { code = result.ErrorCode },
                statusCode: statusCode);
        }

        var deck = await deckService.GetAsync(currentUser.UserId, deckId, cancellationToken);
        return deck is null
            ? Results.NotFound()
            : Results.Ok(DeckResponse.From(deck));
    }

    private static async Task<IResult> ExportAsync(
        Guid deckId,
        ICurrentUser currentUser,
        UserDeckService deckService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        var deck = await deckService.GetAsync(currentUser.UserId, deckId, cancellationToken);
        if (deck is null)
        {
            return Results.NotFound();
        }

        if (deck.Status != PersonalDeckStatus.Confirmed)
        {
            return Results.Conflict(new { code = "deck_not_confirmed" });
        }

        var json = DeckJsonV1Exporter.Export(deck);
        return Results.Content(json, "application/json", Encoding.UTF8);
    }

    private static async Task<IResult> DeleteAsync(
        Guid deckId,
        ICurrentUser currentUser,
        UserDeckService deckService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        var deleted = await deckService.DeleteAsync(currentUser.UserId, deckId, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static bool HasJsonContentType(HttpRequest request)
    {
        return MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType)
            && (string.Equals(contentType.MediaType, "application/json", StringComparison.OrdinalIgnoreCase)
                || contentType.MediaType?.EndsWith("+json", StringComparison.OrdinalIgnoreCase) == true);
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record ConfirmDeckRequest(
        IReadOnlyList<Guid>? ApprovedCardIds,
        IReadOnlyList<Guid>? ExcludedCardIds);

    private sealed record DeckSummaryResponse(
        Guid Id,
        string Title,
        string Status,
        int CardCount,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc)
    {
        public static DeckSummaryResponse From(PersonalDeckSummary deck) =>
            new(deck.Id, deck.Title, FormatStatus(deck.Status), deck.CardCount, deck.CreatedAtUtc, deck.UpdatedAtUtc);
    }

    private sealed record DeckResponse(
        Guid Id,
        string Title,
        string Status,
        IReadOnlyList<DeckCard> Cards,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc)
    {
        public static DeckResponse From(PersonalDeck deck) =>
            new(deck.Id, deck.Title, FormatStatus(deck.Status), deck.Cards, deck.CreatedAtUtc, deck.UpdatedAtUtc);
    }

    private static string FormatStatus(PersonalDeckStatus status) =>
        status.ToString().ToLowerInvariant();
}
