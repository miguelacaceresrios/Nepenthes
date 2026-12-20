using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Auditing;
using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Time;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Identity;

public sealed class UserService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser,
    IAuditLogger auditLogger,
    TimeProvider timeProvider)
{
    public async Task<PagedResult<UserDto>> SearchAsync(UserSearchQuery query, CancellationToken cancellationToken)
    {
        var users = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            users = users.Where(user => user.FullName.Contains(term) || user.Username.Contains(term));
        }

        if (query.Role is { } role)
        {
            users = users.Where(user => user.Role == role);
        }

        if (!query.IncludeInactive)
        {
            users = users.Where(user => user.IsActive);
        }

        var now = timeProvider.GetUtcDateTime();

        return await users
            .OrderByDescending(user => user.IsActive)
            .ThenBy(user => user.FullName)
            .ToPagedResultAsync(
                user => new UserDto(
                    user.Id,
                    user.FullName,
                    user.Username,
                    user.Role,
                    user.IsActive,
                    user.MustChangePassword,
                    user.LockoutEndsAt != null && user.LockoutEndsAt > now,
                    user.LastLoginAt,
                    user.CreatedAt),
                query,
                cancellationToken);
    }

    public async Task<UserDto> GetAsync(int id, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        return ToDto(user);
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        await EnsureUsernameIsAvailableAsync(request.Username, excludeId: null, cancellationToken);

        var user = new User(request.FullName, request.Username, passwordHasher.Hash(request.Password), request.Role);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        auditLogger.Record(AuditAction.UserCreated, nameof(User), user.Id, newValues: new { user.Username, user.FullName, user.Role });
        await db.SaveChangesAsync(cancellationToken);

        return ToDto(user);
    }

    public async Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        await EnsureUsernameIsAvailableAsync(request.Username, id, cancellationToken);

        var previous = new { user.FullName, user.Username, user.Role };

        if (previous.Role == UserRole.Admin && request.Role != UserRole.Admin)
        {
            await EnsureAnotherActiveAdminExistsAsync(id, "No puedes quitar el rol de administrador al único administrador activo.", cancellationToken);
        }

        user.UpdateProfile(request.FullName, request.Username);
        user.ChangeRole(request.Role);

        var current = new { user.FullName, user.Username, user.Role };
        if (previous.Role != current.Role)
        {
            auditLogger.Record(AuditAction.UserRoleChanged, nameof(User), user.Id, new { previous.Role }, new { current.Role });
            await RevokeSessionsAsync(user.Id, cancellationToken);
        }

        if (previous.FullName != current.FullName || previous.Username != current.Username)
        {
            auditLogger.Record(
                AuditAction.UserUpdated,
                nameof(User),
                user.Id,
                new { previous.FullName, previous.Username },
                new { current.FullName, current.Username });
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(user);
    }

    public async Task SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        if (user.IsActive == isActive)
        {
            return;
        }

        if (!isActive)
        {
            if (user.Id == currentUser.RequireUserId())
            {
                throw new ConflictException("user.cannot_deactivate_self", "No puedes desactivar tu propio usuario.");
            }

            if (user.Role == UserRole.Admin)
            {
                await EnsureAnotherActiveAdminExistsAsync(id, "No puedes desactivar al único administrador activo.", cancellationToken);
            }

            await RevokeSessionsAsync(user.Id, cancellationToken);
        }

        user.SetActive(isActive);
        auditLogger.Record(isActive ? AuditAction.UserActivated : AuditAction.UserDeactivated, nameof(User), user.Id);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ResetPasswordAsync(int id, ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);

        user.SetPassword(passwordHasher.Hash(request.NewPassword), mustChangePassword: true);
        await RevokeSessionsAsync(user.Id, cancellationToken);
        auditLogger.Record(AuditAction.PasswordReset, nameof(User), user.Id);

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<User> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Users.FirstOrDefaultAsync(user => user.Id == id, cancellationToken)
        ?? throw new NotFoundException("Usuario", id);

    private async Task EnsureUsernameIsAvailableAsync(string username, int? excludeId, CancellationToken cancellationToken)
    {
        var normalized = User.NormalizeUsername(username);
        if (await db.Users.AnyAsync(user => user.Username == normalized && user.Id != excludeId, cancellationToken))
        {
            throw new ConflictException("user.duplicate_username", $"El usuario '{normalized}' ya existe.");
        }
    }

    private async Task EnsureAnotherActiveAdminExistsAsync(int userId, string message, CancellationToken cancellationToken)
    {
        var otherAdminExists = await db.Users.AnyAsync(
            user => user.Id != userId && user.Role == UserRole.Admin && user.IsActive,
            cancellationToken);

        if (!otherAdminExists)
        {
            throw new ConflictException("user.last_admin", message);
        }
    }

    private async Task RevokeSessionsAsync(int userId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcDateTime();
        var tokens = await db.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in tokens)
        {
            token.Revoke(now);
        }
    }

    private UserDto ToDto(User user) => new(
        user.Id,
        user.FullName,
        user.Username,
        user.Role,
        user.IsActive,
        user.MustChangePassword,
        user.IsLockedOut(timeProvider.GetUtcDateTime()),
        user.LastLoginAt,
        user.CreatedAt);
}
