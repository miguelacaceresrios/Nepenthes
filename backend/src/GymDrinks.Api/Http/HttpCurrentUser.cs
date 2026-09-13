using System.Globalization;
using System.Security.Claims;
using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Domain.Identity;
using GymDrinks.Infrastructure.Identity;

namespace GymDrinks.Api.Http;

internal sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public int? UserId =>
        int.TryParse(Principal?.FindFirstValue(GymDrinksClaims.UserId), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    public UserRole? Role =>
        Enum.TryParse<UserRole>(Principal?.FindFirstValue(GymDrinksClaims.Role), out var role) ? role : null;

    public string? IpAddress => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
