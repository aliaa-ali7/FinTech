using FinTech.Identity.Application.Auth;

namespace FinTech.Identity.API.Endpoints;

/// <summary>
/// The refresh token travels only in this cookie. HttpOnly: page scripts cannot read it, so an XSS bug
/// cannot steal it. Secure: only sent over HTTPS (browsers treat http://localhost as secure).
/// SameSite=Strict: other sites cannot make the browser send it. Path=/api/auth: it is not sent with
/// any other API call.
/// </summary>
internal static class RefreshTokenCookie
{
    public const string Name = "fintech_refresh";
    public const string Path = "/api/auth";

    public static string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var value) && !string.IsNullOrEmpty(value) ? value : null;

    public static void Write(HttpResponse response, AuthTokens tokens) =>
        response.Cookies.Append(Name, tokens.RefreshToken, CreateOptions(
            new DateTimeOffset(DateTime.SpecifyKind(tokens.RefreshTokenExpiresAtUtc, DateTimeKind.Utc))));

    public static void Clear(HttpResponse response) => response.Cookies.Delete(Name, CreateOptions(expires: null));

    // Delete must use the same path, or the browser keeps the cookie.
    private static CookieOptions CreateOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expires,
        IsEssential = true,
    };
}
