using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services;

/// <summary>Users, roles, audit logs and system settings (read-only). Never returns password hashes.</summary>
public sealed class AdminService : IAdminService
{
    private readonly HRDbContext _db;

    public AdminService(HRDbContext db) => _db = db;

    public Task<PagedResult<UserDto>> GetUsersAsync(UserQuery q, CancellationToken ct)
    {
        var query = _db.Users.AsNoTracking();
        if (q.RoleId is { } r) query = query.Where(u => u.UserRoles.Any(ur => ur.RoleId == r));
        if (q.IsActive is { } a) query = query.Where(u => u.IsActive == a);
        if (q.Term() is { } s)
            query = query.Where(u => u.Username.Contains(s) || u.Email.Contains(s) ||
                                     (u.Employee != null && (u.Employee.FirstName.Contains(s) || u.Employee.LastName.Contains(s))));

        query = q.SortBy?.ToLowerInvariant() switch
        {
            "lastlogin" => q.Desc() ? query.OrderByDescending(u => u.LastLoginAt) : query.OrderBy(u => u.LastLoginAt),
            _ => q.Desc() ? query.OrderByDescending(u => u.Username) : query.OrderBy(u => u.Username),
        };

        return query.Select(u => new UserDto(u.Id, u.Username, u.Email,
                u.Employee != null ? u.Employee.EmployeeCode : null,
                u.Employee != null ? u.Employee.FirstName + " " + u.Employee.LastName : null,
                u.UserRoles.OrderBy(ur => ur.Role.Name).Select(ur => ur.Role.Name).ToList(),
                u.IsActive, u.FailedLoginCount, u.LockoutEnd, u.LastLoginAt, u.CreatedAt))
            .ToPagedAsync(q, ct);
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct) =>
        await _db.Roles.AsNoTracking().OrderBy(r => r.Id)
            .Select(r => new RoleDto(r.Id, r.Name, r.Description, r.UserRoles.Count,
                r.UserRoles.OrderBy(ur => ur.User.Username).Select(ur => ur.User.Username).Take(50).ToList()))
            .ToListAsync(ct);

    public Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQuery q, CancellationToken ct)
    {
        var query = _db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q.Action)) query = query.Where(l => l.Action == q.Action);
        if (q.From is { } f)
        {
            var start = new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), Configuration.SriLankaTime.Offset);
            query = query.Where(l => l.Timestamp >= start);
        }
        if (q.To is { } t)
        {
            var end = new DateTimeOffset(t.AddDays(1).ToDateTime(TimeOnly.MinValue), Configuration.SriLankaTime.Offset);
            query = query.Where(l => l.Timestamp < end);
        }
        if (q.Term() is { } s)
            query = query.Where(l => (l.User != null && l.User.Username.Contains(s)) || (l.EntityName != null && l.EntityName.Contains(s)) ||
                                     (l.EntityId != null && l.EntityId == s) || (l.IpAddress != null && l.IpAddress.Contains(s)));

        query = q.Desc() || q.SortBy is null ? query.OrderByDescending(l => l.Timestamp).ThenByDescending(l => l.Id) : query.OrderBy(l => l.Timestamp).ThenBy(l => l.Id);

        return query.Select(l => new AuditLogDto(l.Id, l.Timestamp, l.User != null ? l.User.Username : null, l.Action, l.EntityName,
                l.EntityId, l.Details, l.IpAddress))
            .ToPagedAsync(q, ct);
    }

    public async Task<IReadOnlyList<string>> GetAuditActionsAsync(CancellationToken ct) =>
        await _db.AuditLogs.Select(l => l.Action).Distinct().OrderBy(a => a).ToListAsync(ct);

    public async Task<IReadOnlyList<SystemSettingDto>> GetSettingsAsync(CancellationToken ct) =>
        await _db.SystemSettings.AsNoTracking().OrderBy(s => s.Category).ThenBy(s => s.Key)
            .Select(s => new SystemSettingDto(s.Id, s.Category, s.Key, s.Value, s.Description, s.UpdatedAt))
            .ToListAsync(ct);
}
