namespace GymDrinks.Domain.Identity;

/// <summary>
/// Token de renovación de sesión. Solo se persiste su hash; el valor en claro vive en la cookie del cliente.
/// </summary>
public sealed class RefreshToken
{
    public const int TokenHashLength = 64;

    private RefreshToken()
    {
    }

    public RefreshToken(User user, string tokenHash, DateTime createdAt, DateTime expiresAt)
    {
        User = user;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public long Id { get; private set; }
    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }

    public bool IsActive(DateTime now) => RevokedAt is null && ExpiresAt > now;

    public void Revoke(DateTime revokedAt) => RevokedAt ??= revokedAt;
}
