using System.Security.Claims;

namespace MediaReviewsPortal.Infrastructure;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    public static string GetDisplayName(this ClaimsPrincipal user)
        => user.FindFirstValue("DisplayName") ?? user.Identity?.Name ?? "Гость";

    public static string GetAvatarColor(this ClaimsPrincipal user)
        => user.FindFirstValue("AvatarColor") ?? "#6366f1";
}
