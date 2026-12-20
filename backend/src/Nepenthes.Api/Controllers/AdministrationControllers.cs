using Nepenthes.Api.Extensions;
using Nepenthes.Application.Auditing;
using Nepenthes.Application.Common.Contracts;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Identity;
using Nepenthes.Application.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Nepenthes.Api.Controllers;

[Route("api/users")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class UsersController(UserService users) : ApiControllerBase
{
    [HttpGet]
    public Task<PagedResult<UserDto>> Search([FromQuery] UserSearchQuery query, CancellationToken cancellationToken) =>
        users.SearchAsync(query, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<UserDto> Get(int id, CancellationToken cancellationToken) => users.GetAsync(id, cancellationToken);

    /// <summary>Crea un usuario con contraseña temporal; deberá cambiarla al iniciar sesión.</summary>
    [HttpPost]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await users.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = user.Id }, user);
    }

    [HttpPut("{id:int}")]
    public Task<UserDto> Update(int id, UpdateUserRequest request, CancellationToken cancellationToken) =>
        users.UpdateAsync(id, request, cancellationToken);

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        await users.SetActiveAsync(id, request.IsActive, cancellationToken);
        return NoContent();
    }

    /// <summary>Asigna una contraseña temporal, desbloquea la cuenta y cierra sus sesiones abiertas.</summary>
    [HttpPost("{id:int}/reset-password")]
    [EnableRateLimiting(RateLimitPolicies.Sensitive)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> ResetPassword(int id, ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await users.ResetPasswordAsync(id, request, cancellationToken);
        return NoContent();
    }
}

[Route("api/audit-logs")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class AuditLogsController(AuditLogService auditLogs) : ApiControllerBase
{
    [HttpGet]
    public Task<PagedResult<AuditLogDto>> Search([FromQuery] AuditLogQuery query, CancellationToken cancellationToken) =>
        auditLogs.SearchAsync(query, cancellationToken);
}

[Route("api/settings")]
public sealed class SettingsController(BusinessSettingsService settings) : ApiControllerBase
{
    /// <summary>Datos del negocio (moneda, zona horaria, encabezado del ticket). Todos los roles.</summary>
    [HttpGet]
    public Task<BusinessSettingsDto> Get(CancellationToken cancellationToken) => settings.GetAsync(cancellationToken);

    [HttpPut]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    public Task<BusinessSettingsDto> Update(UpdateBusinessSettingsRequest request, CancellationToken cancellationToken) =>
        settings.UpdateAsync(request, cancellationToken);
}
