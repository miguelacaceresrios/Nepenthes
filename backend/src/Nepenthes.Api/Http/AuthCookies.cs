using Nepenthes.Application.Identity;

namespace Nepenthes.Api.Http;

public sealed class AuthCookieOptions
{
    public const string SectionName = "Auth:Cookies";

    /// <summary>Solo desactivar en desarrollo local sin HTTPS fuera de localhost.</summary>
    public bool Secure { get; set; } = true;
}

/// <summary>
/// Tokens de sesión en cookies httpOnly y SameSite=Strict: inaccesibles desde JavaScript y no enviadas por otros sitios.
/// </summary>
public static class AuthCookies
{
    public const string AccessToken = "np_access";
    public const string RefreshToken = "np_refresh";

    public static void Write(HttpResponse response, AuthSession session, AuthCookieOptions options)
    {
        response.Cookies.Append(AccessToken, session.AccessToken, Build(options, session.AccessTokenExpiresAt));
        response.Cookies.Append(RefreshToken, session.RefreshToken, Build(options, session.RefreshTokenExpiresAt));
    }

    public static void Clear(HttpResponse response, AuthCookieOptions options)
    {
        response.Cookies.Delete(AccessToken, Build(options, expiresAt: null));
        response.Cookies.Delete(RefreshToken, Build(options, expiresAt: null));
    }

    private static CookieOptions Build(AuthCookieOptions options, DateTime? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = options.Secure,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        IsEssential = true,
        Expires = expiresAt,
    };
}
