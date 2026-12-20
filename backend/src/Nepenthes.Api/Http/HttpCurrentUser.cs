using System.Globalization;
using System.Security.Claims;
using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Domain.Identity;
using Nepenthes.Infrastructure.Identity;

namespace Nepenthes.Api.Http;

internal sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public int? UserId =>
        int.TryParse(Principal?.FindFirstValue(NepenthesClaims.UserId), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    public UserRole? Role =>
        Enum.TryParse<UserRole>(Principal?.FindFirstValue(NepenthesClaims.Role), out var role) ? role : null;

    public string? IpAddress => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
