using GymDrinks.Application.Common.Exceptions;
using GymDrinks.Domain.Identity;

namespace GymDrinks.Application.Common.Abstractions;

public interface ICurrentUser
{
    int? UserId { get; }
    UserRole? Role { get; }
    string? IpAddress { get; }
}

public static class CurrentUserExtensions
{
    public static int RequireUserId(this ICurrentUser currentUser) =>
        currentUser.UserId ?? throw new UnauthorizedException("auth.required", "Debes iniciar sesión.");

    public static bool IsAdmin(this ICurrentUser currentUser) => currentUser.Role == UserRole.Admin;
}
