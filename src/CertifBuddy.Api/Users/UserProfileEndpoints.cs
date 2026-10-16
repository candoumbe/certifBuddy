using CertifBuddy.Application.Users;
using CertifBuddy.Domain.Users;
using Microsoft.AspNetCore.Mvc;

namespace CertifBuddy.Api.Users;

public static class UserProfileEndpoints
{
    public static IEndpointRouteBuilder MapUserProfileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/me").RequireAuthorization();
        group.MapGet("/profile", GetProfileAsync);
        group.MapPut("/profile", UpdateProfileAsync);
        return endpoints;
    }

    private static async Task<IResult> GetProfileAsync(
        HttpContext httpContext,
        ICurrentUser currentUser,
        UserProfileService profileService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        var profile = await profileService.GetOrCreateAsync(
            currentUser.UserId,
            httpContext.Request.Headers.AcceptLanguage.ToString(),
            cancellationToken);

        return Results.Ok(UserProfileResponse.From(profile));
    }

    private static async Task<IResult> UpdateProfileAsync(
        [FromBody] UpdateUserProfileRequest request,
        ICurrentUser currentUser,
        UserProfileService profileService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Results.Unauthorized();
        }

        if (!IsSupportedLanguage(request.UiLanguage))
        {
            return Results.BadRequest(new
            {
                code = "invalid_language",
                message = "uiLanguage must be 'fr' or 'en'."
            });
        }

        var displayName = request.DisplayName?.Trim();
        if (displayName?.Length > 100)
        {
            return Results.BadRequest(new
            {
                code = "invalid_display_name",
                message = "displayName must be at most 100 characters."
            });
        }

        var profile = await profileService.UpdateAsync(
            currentUser.UserId,
            string.IsNullOrEmpty(displayName) ? null : displayName,
            request.UiLanguage.ToLowerInvariant(),
            cancellationToken);

        return Results.Ok(UserProfileResponse.From(profile));
    }

    private static bool IsSupportedLanguage(string? language) =>
        string.Equals(language, "fr", StringComparison.OrdinalIgnoreCase)
        || string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);

    public sealed record UpdateUserProfileRequest(string? DisplayName, string UiLanguage);

    private sealed record UserProfileResponse(
        string UserId,
        string? DisplayName,
        string UiLanguage,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc)
    {
        public static UserProfileResponse From(UserProfile profile) =>
            new(
                profile.UserId,
                profile.DisplayName,
                profile.UiLanguage,
                profile.CreatedAtUtc,
                profile.UpdatedAtUtc);
    }
}
