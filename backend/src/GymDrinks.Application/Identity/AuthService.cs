using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Auditing;
using GymDrinks.Application.Common.Exceptions;
using GymDrinks.Application.Common.Options;
using GymDrinks.Application.Common.Time;
using GymDrinks.Domain.Auditing;
using GymDrinks.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GymDrinks.Application.Identity;

public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IAuditLogger auditLogger,
    ICurrentUser currentUser,
    IOptions<SecurityOptions> securityOptions,
    TimeProvider timeProvider)
{
    // Se verifica contra este hash cuando el usuario no existe, para que el tiempo de respuesta
    // no revele qué nombres de usuario están registrados.
    private static string? _dummyPasswordHash;

    private SecurityOptions Options => securityOptions.Value;

    public async Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var username = User.NormalizeUsername(request.Username);
        var user = await db.Users.FirstOrDefaultAsync(item => item.Username == username, cancellationToken);
        var now = timeProvider.GetUtcDateTime();

        if (user is null)
        {
            _dummyPasswordHash ??= passwordHasher.Hash(Guid.NewGuid().ToString("N"));
            passwordHasher.Verify(request.Password, _dummyPasswordHash);
            throw InvalidCredentials();
        }

        if (user.IsLockedOut(now))
        {
            var minutesLeft = Math.Max(1, (int)Math.Ceiling((user.LockoutEndsAt!.Value - now).TotalMinutes));
            throw new UnauthorizedException(
                "auth.locked_out",
                $"Cuenta bloqueada temporalmente por intentos fallidos. Intenta de nuevo en {minutesLeft} minuto(s).");
        }

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            var lockedNow = user.RegisterFailedLogin(now, Options.MaxFailedLoginAttempts, TimeSpan.FromMinutes(Options.LockoutMinutes));
            auditLogger.Record(
                lockedNow ? AuditAction.UserLockedOut : AuditAction.LoginFailed,
                nameof(User),
                user.Id,
                actorUserId: user.Id);
            await db.SaveChangesAsync(cancellationToken);
            throw InvalidCredentials();
        }

        if (!user.IsActive)
        {
            throw new UnauthorizedException("auth.inactive", "Tu usuario está desactivado. Contacta al administrador.");
        }

        user.RegisterSuccessfulLogin(now);
        var session = IssueSession(user, now);
        await db.SaveChangesAsync(cancellationToken);

        return session;
    }

    public async Task<AuthSession> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw SessionExpired();
        }

        var tokenHash = tokenService.HashRefreshToken(refreshToken);
        var storedToken = await db.RefreshTokens
            .Include(token => token.User)
            .FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken)
            ?? throw SessionExpired();

        var now = timeProvider.GetUtcDateTime();

        if (storedToken.RevokedAt is { } revokedAt)
        {
            var withinGracePeriod = now - revokedAt <= TimeSpan.FromSeconds(Options.RefreshTokenReuseGraceSeconds);
            if (!withinGracePeriod)
            {
                // Reutilizar un token ya rotado fuera del margen indica posible robo: se cierran todas las sesiones.
                await RevokeAllSessionsAsync(storedToken.UserId, now, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                throw SessionExpired();
            }
        }

        if (storedToken.ExpiresAt <= now || !storedToken.User.IsActive)
        {
            throw SessionExpired();
        }

        storedToken.Revoke(now);
        var session = IssueSession(storedToken.User, now);
        await db.SaveChangesAsync(cancellationToken);

        return session;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var tokenHash = tokenService.HashRefreshToken(refreshToken);
        var storedToken = await db.RefreshTokens.FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);
        if (storedToken is null)
        {
            return;
        }

        storedToken.Revoke(timeProvider.GetUtcDateTime());
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<SessionUserDto> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var user = await FindCurrentUserAsync(cancellationToken);
        return ToSessionUser(user);
    }

    public async Task<AuthSession> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await FindCurrentUserAsync(cancellationToken);

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw new ConflictException("auth.wrong_password", "La contraseña actual no es correcta.");
        }

        var now = timeProvider.GetUtcDateTime();
        user.SetPassword(passwordHasher.Hash(request.NewPassword), mustChangePassword: false);
        await RevokeAllSessionsAsync(user.Id, now, cancellationToken);

        var session = IssueSession(user, now);
        await db.SaveChangesAsync(cancellationToken);

        return session;
    }

    private async Task<User> FindCurrentUserAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstOrDefaultAsync(item => item.Id == userId, cancellationToken);

        return user is { IsActive: true } ? user : throw SessionExpired();
    }

    private AuthSession IssueSession(User user, DateTime now)
    {
        var accessToken = tokenService.CreateAccessToken(user);
        var refreshToken = tokenService.GenerateRefreshToken();
        var refreshExpiresAt = now.AddHours(Options.RefreshTokenHours);

        db.RefreshTokens.Add(new RefreshToken(user, tokenService.HashRefreshToken(refreshToken), now, refreshExpiresAt));

        return new AuthSession(accessToken.Token, accessToken.ExpiresAt, refreshToken, refreshExpiresAt, ToSessionUser(user));
    }

    private async Task RevokeAllSessionsAsync(int userId, DateTime now, CancellationToken cancellationToken)
    {
        var activeTokens = await db.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke(now);
        }
    }

    private static SessionUserDto ToSessionUser(User user) =>
        new(user.Id, user.FullName, user.Username, user.Role, user.MustChangePassword);

    private static UnauthorizedException InvalidCredentials() =>
        new("auth.invalid_credentials", "Usuario o contraseña incorrectos.");

    private static UnauthorizedException SessionExpired() =>
        new("auth.session_expired", "Tu sesión expiró. Inicia sesión de nuevo.");
}
