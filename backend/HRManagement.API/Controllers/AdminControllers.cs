using HRManagement.API.Authorization;
using Microsoft.AspNetCore.Authorization;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.API.Controllers;

// Administration endpoints (read-only). Must be restricted to System Administrators once
// authentication is implemented; until then run the API on the local development machine only.

[ApiController]
[Authorize(Policy = Policies.SystemAdmin)]
[Route("api/users")]
[Produces("application/json")]
public sealed class UsersController : ControllerBase
{
    private readonly IAdminService _admin;
    public UsersController(IAdminService admin) => _admin = admin;

    /// <summary>User accounts with roles (no credential data).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> Get([FromQuery] UserQuery query, CancellationToken ct) =>
        Ok(await _admin.GetUsersAsync(query, ct));
}

[ApiController]
[Authorize(Policy = Policies.SystemAdmin)]
[Route("api/roles")]
[Produces("application/json")]
public sealed class RolesController : ControllerBase
{
    private readonly IAdminService _admin;
    public RolesController(IAdminService admin) => _admin = admin;

    /// <summary>Roles with member counts and usernames.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RoleDto>>> Get(CancellationToken ct) => Ok(await _admin.GetRolesAsync(ct));
}

[ApiController]
[Authorize(Policy = Policies.SystemAdmin)]
[Route("api/audit-logs")]
[Produces("application/json")]
public sealed class AuditLogsController : ControllerBase
{
    private readonly IAdminService _admin;
    public AuditLogsController(IAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> Get([FromQuery] AuditLogQuery query, CancellationToken ct) =>
        Ok(await _admin.GetAuditLogsAsync(query, ct));

    /// <summary>Distinct audit actions, for filters.</summary>
    [HttpGet("actions")]
    public async Task<ActionResult<IReadOnlyList<string>>> Actions(CancellationToken ct) => Ok(await _admin.GetAuditActionsAsync(ct));
}

[ApiController]
[Authorize(Policy = Policies.SystemAdmin)]
[Route("api/settings")]
[Produces("application/json")]
public sealed class SettingsController : ControllerBase
{
    private readonly IAdminService _admin;
    public SettingsController(IAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SystemSettingDto>>> Get(CancellationToken ct) => Ok(await _admin.GetSettingsAsync(ct));
}
