using Nepenthes.Api.Extensions;
using Nepenthes.Api.Http;
using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Nepenthes.Api.Controllers;

public sealed record LoginResponse(SessionUserDto User, string AccessToken, DateTime AccessTokenExpiresAt);

public sealed record SessionResponse(SessionUserDto User, DateTime AccessTokenExpiresAt);

[Route("api/auth")]
public sealed class AuthController(AuthService authService, IOptions<AuthCookieOptions> cookieOptions) : ApiControllerBase
{
    /// <summary>Inicia sesión. Establece las cookies de sesión y devuelve el token para clientes que usen el header Authorization.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<LoginResponse> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var session = await authService.LoginAsync(request, cancellationToken);
        AuthCookies.Write(Response, session, cookieOptions.Value);

        return new LoginResponse(session.User, session.AccessToken, session.AccessTokenExpiresAt);
    }

    /// <summary>Renueva la sesión con el refresh token de la cookie (rotación en cada uso).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Session)]
    public async Task<ActionResult<SessionResponse>> Refresh(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(AuthCookies.RefreshToken, out var refreshToken);

        try
        {
            var session = await authService.RefreshAsync(refreshToken, cancellationToken);
            AuthCookies.Write(Response, session, cookieOptions.Value);
            return new SessionResponse(session.User, session.AccessTokenExpiresAt);
        }
        catch (UnauthorizedException exception)
        {
            // Se responde aquí y no con el manejador global para conservar el borrado de cookies.
            AuthCookies.Clear(Response, cookieOptions.Value);
            return ApiProblems.ToResult(HttpContext, StatusCodes.Status401Unauthorized, exception.Code, "No autorizado", exception.Message);
        }
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Session)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Logout(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(AuthCookies.RefreshToken, out var refreshToken);
        await authService.LogoutAsync(refreshToken, cancellationToken);
        AuthCookies.Clear(Response, cookieOptions.Value);

        return NoContent();
    }

    [HttpGet("me")]
    public Task<SessionUserDto> Me(CancellationToken cancellationToken) => authService.GetCurrentUserAsync(cancellationToken);

    [HttpPost("change-password")]
    [EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<SessionResponse> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var session = await authService.ChangePasswordAsync(request, cancellationToken);
        AuthCookies.Write(Response, session, cookieOptions.Value);

        return new SessionResponse(session.User, session.AccessTokenExpiresAt);
    }
}
