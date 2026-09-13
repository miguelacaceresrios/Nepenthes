using GymDrinks.Domain.Common;

namespace GymDrinks.Domain.Identity;

public sealed class User : IHasTimestamps
{
    public const int FullNameMaxLength = 100;
    public const int UsernameMaxLength = 40;
    public const int PasswordHashMaxLength = 100;

    private User()
    {
    }

    /// <summary>
    /// Todo usuario nuevo debe cambiar la contraseña asignada en su primer inicio de sesión.
    /// </summary>
    public User(string fullName, string username, string passwordHash, UserRole role)
    {
        UpdateProfile(fullName, username);
        ChangeRole(role);
        SetPassword(passwordHash, mustChangePassword: true);
    }

    public int Id { get; private set; }
    public string FullName { get; private set; } = string.Empty;
    public string Username { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool MustChangePassword { get; private set; }
    public int FailedLoginCount { get; private set; }
    public DateTime? LockoutEndsAt { get; private set; }
    public DateTime? LastLoginAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();

    public bool IsLockedOut(DateTime now) => LockoutEndsAt > now;

    public void UpdateProfile(string fullName, string username)
    {
        FullName = Guard.Required(fullName, "nombre completo", FullNameMaxLength);
        Username = NormalizeUsername(Guard.Required(username, "usuario", UsernameMaxLength));
    }

    public void ChangeRole(UserRole role)
    {
        if (!Enum.IsDefined(role))
        {
            throw new DomainException("user.invalid_role", "Rol no válido.");
        }

        Role = role;
    }

    public void SetPassword(string passwordHash, bool mustChangePassword)
    {
        PasswordHash = Guard.Required(passwordHash, "contraseña", PasswordHashMaxLength);
        MustChangePassword = mustChangePassword;
        FailedLoginCount = 0;
        LockoutEndsAt = null;
    }

    public void SetActive(bool isActive) => IsActive = isActive;

    public void RegisterSuccessfulLogin(DateTime now)
    {
        FailedLoginCount = 0;
        LockoutEndsAt = null;
        LastLoginAt = now;
    }

    /// <returns>true si este intento fallido dejó la cuenta bloqueada.</returns>
    public bool RegisterFailedLogin(DateTime now, int maxFailedAttempts, TimeSpan lockoutDuration)
    {
        FailedLoginCount++;
        if (FailedLoginCount < maxFailedAttempts)
        {
            return false;
        }

        FailedLoginCount = 0;
        LockoutEndsAt = now + lockoutDuration;
        return true;
    }
}
