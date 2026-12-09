using System.Text.Json;
using HRManagement.API.Configuration;
using HRManagement.API.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Data.Seed;

/// <summary>Sample users, role assignments and audit-log history (all fictional).</summary>
public sealed partial class DatabaseSeeder
{
    private const string SysAdminUsername = "sysadmin";
    private const string DisabledUsername = "hr.temp";
    private const string LockedOutEmployee = "EMP0045";

    /// <summary>Designation title → extra roles (every employee account also gets "Employee").</summary>
    private static readonly Dictionary<string, string[]> RolesByDesignation = new()
    {
        ["HR Manager"] = new[] { "HR Manager" },
        ["Senior HR Executive"] = new[] { "HR Officer" },
        ["HR Executive"] = new[] { "HR Officer" },
        ["HR Portal Operating Officer"] = new[] { "HR Portal Operating Officer" },
        ["IT Manager"] = new[] { "System Administrator" },
        ["Systems Administrator"] = new[] { "System Administrator" },
    };

    // ------------------------------------------------------------------ users + roles

    /// <summary>
    /// One account per employee (username = employee code in lower case) plus a system administrator
    /// and a disabled temporary HR account. Passwords are hashed with ASP.NET Core Identity's
    /// <see cref="PasswordHasher{TUser}"/> (PBKDF2). The plain sample password comes from
    /// configuration <c>Seed:SampleUserPassword</c>; when it is missing, users are not seeded.
    /// </summary>
    private async Task SeedUsersAsync(CancellationToken ct)
    {
        var password = _config["Seed:SampleUserPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            _logger.LogWarning("Seed:SampleUserPassword is not configured — Users/UserRoles skipped.");
            return;
        }

        var hasher = new PasswordHasher<User>();
        var roles = await _db.Roles.ToDictionaryAsync(r => r.Name, ct);
        var users = await _db.Users.Include(u => u.UserRoles).ToDictionaryAsync(u => u.Username, ct);
        var employees = await _db.Employees.Include(e => e.Designation).OrderBy(e => e.EmployeeCode).ToListAsync(ct);

        var plan = new List<(string Username, string Email, Employee? Employee, string[] Roles, bool Active, DateTimeOffset Created)>
        {
            (SysAdminUsername, "sysadmin@sample-hr.test", null, new[] { "System Administrator" }, true, _seedTimestamp),
            (DisabledUsername, "hr.temp@sample-hr.test", null, new[] { "HR Officer" }, false, _seedTimestamp),
        };
        foreach (var (e, i) in employees.Select((e, i) => (e, i)))
        {
            var extra = RolesByDesignation.TryGetValue(e.Designation.Title, out var r) ? r : Array.Empty<string>();
            plan.Add((e.EmployeeCode.ToLowerInvariant(), e.Email, e, extra.Append("Employee").ToArray(), true,
                _seedTimestamp.AddMinutes(5 + i)));
        }

        foreach (var p in plan)
        {
            if (!users.TryGetValue(p.Username, out var user))
            {
                user = new User
                {
                    Username = p.Username,
                    Email = p.Email,
                    EmployeeId = p.Employee?.Id,
                    IsActive = p.Active,
                    CreatedAt = p.Created,
                    UpdatedAt = p.Created,
                };
                user.PasswordHash = hasher.HashPassword(user, password);
                _db.Users.Add(user);
                users[p.Username] = user;
            }

            foreach (var roleName in p.Roles)
            {
                var role = roles[roleName];
                if (!user.UserRoles.Any(ur => ur.RoleId == role.Id || ur.Role == role))
                    user.UserRoles.Add(new UserRole { Role = role, AssignedAt = p.Created });
            }
        }
        await SaveAsync("Users/UserRoles", ct);
    }

    // ------------------------------------------------------------------ audit log

    /// <summary>
    /// Audit history for the sample period: user creation, logins (incl. failed logins and one
    /// lockout), leave applications and decisions, manual attendance entries, employee record
    /// updates, weekly report generation and monthly payroll processing. Only generated when the
    /// AuditLogs table is empty. Also sets Users.LastLoginAt / FailedLoginCount / LockoutEnd to match.
    /// </summary>
    private async Task SeedAuditLogsAsync(CancellationToken ct)
    {
        if (await _db.AuditLogs.AnyAsync(ct))
        {
            _logger.LogInformation("AuditLogs already present — skipped.");
            return;
        }

        var users = await _db.Users.Include(u => u.Employee).ThenInclude(e => e!.Designation)
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role).OrderBy(u => u.Id).ToListAsync(ct);
        if (users.Count == 0)
        {
            _logger.LogInformation("No users — AuditLogs skipped.");
            return;
        }

        var rng = new Random(BaseSeed + 6);
        var holidays = (await _db.Holidays.Select(h => h.HolidayDate).ToListAsync(ct)).ToHashSet();
        var userByEmployee = users.Where(u => u.EmployeeId != null).ToDictionary(u => u.EmployeeId!.Value);
        var ip = users.ToDictionary(u => u.Id, u => IpFor(u));
        bool Has(User u, string role) => u.UserRoles.Any(r => r.Role.Name == role);

        var sysAdmin = users.Single(u => u.Username == SysAdminUsername);
        var hrManager = users.FirstOrDefault(u => Has(u, "HR Manager")) ?? sysAdmin;
        var hrOfficers = users.Where(u => u.IsActive && Has(u, "HR Officer")).ToList();
        if (hrOfficers.Count == 0) hrOfficers.Add(hrManager);
        var portalOfficer = users.FirstOrDefault(u => Has(u, "HR Portal Operating Officer")) ?? hrManager;
        var staffUsers = users.Where(u => u.IsActive && u.UserRoles.Any(r => r.Role.Name != "Employee")).ToList();

        var logs = new List<AuditLog>();
        void Log(User? u, DateTimeOffset at, string action, string? entity, string? id, object? details, string? address = null) =>
            logs.Add(new AuditLog
            {
                UserId = u?.Id, Timestamp = at, Action = action, EntityName = entity, EntityId = id,
                Details = details is null ? null : JsonSerializer.Serialize(details),
                IpAddress = address ?? (u is null ? "192.168.10.250" : ip[u.Id]),
            });

        // 1. Account creation by the system administrator.
        foreach (var u in users.Where(u => u.Id != sysAdmin.Id))
            Log(sysAdmin, u.CreatedAt, "USER_CREATED", "User", u.Id.ToString(),
                new { u.Username, Roles = u.UserRoles.Select(r => r.Role.Name).ToArray(), u.IsActive }, ip[sysAdmin.Id]);
        var disabled = users.FirstOrDefault(u => u.Username == DisabledUsername);
        if (disabled is not null)
            Log(sysAdmin, new DateTimeOffset(2026, 10, 15, 16, 20, 0, SriLankaTime.Offset), "USER_DEACTIVATED", "User",
                disabled.Id.ToString(), new { disabled.Username, Reason = "Temporary assignment ended (sample)" });

        // 2. Logins: HR/IT staff on most working days, other employees occasionally (self-service).
        var lockedUser = users.FirstOrDefault(u => u.Employee?.EmployeeCode == LockedOutEmployee);
        var lockoutDay = new DateOnly(2026, 12, 7);
        foreach (var date in EachDay(SampleStart, SampleEnd).Where(d => IsWorkingDay(d, holidays)))
        {
            foreach (var u in users.Where(u => u.IsActive))
            {
                var staff = staffUsers.Contains(u);
                var chance = staff ? 0.92 : u.Id == sysAdmin.Id ? 0.5 : 0.12;
                if (rng.NextDouble() >= chance) continue;
                if (u == lockedUser && date == lockoutDay) continue;
                var at = SriLankaTime.At(date, new TimeOnly(8, 40).Add(TimeSpan.FromSeconds(rng.Next(0, staff ? 45 * 60 : 8 * 3600))));
                if (rng.NextDouble() < 0.03)
                    Log(u, at.AddSeconds(-rng.Next(20, 90)), "LOGIN_FAILED", "User", u.Id.ToString(), new { Reason = "Invalid password" });
                Log(u, at, "LOGIN_SUCCESS", "User", u.Id.ToString(), null);
            }

            // Occasional attempts with an unknown username.
            if (rng.NextDouble() < 0.06)
                Log(null, SriLankaTime.At(date, new TimeOnly(rng.Next(7, 20), rng.Next(0, 60))), "LOGIN_FAILED", null, null,
                    new { Username = new[] { "admin", "test", "hradmin", "administrator" }[rng.Next(4)], Reason = "Unknown username" });
        }

        // Lockout scenario: five wrong passwords in a row, account locked for 30 minutes.
        if (lockedUser is not null)
        {
            var first = SriLankaTime.At(lockoutDay, new TimeOnly(16, 35));
            for (var n = 0; n < 5; n++)
                Log(lockedUser, first.AddSeconds(n * 40), "LOGIN_FAILED", "User", lockedUser.Id.ToString(),
                    new { Reason = "Invalid password", Attempt = n + 1 });
            var lockedAt = first.AddSeconds(4 * 40 + 1);
            Log(lockedUser, lockedAt, "ACCOUNT_LOCKED", "User", lockedUser.Id.ToString(), new { Reason = "5 failed login attempts", Minutes = 30 });
            lockedUser.FailedLoginCount = 5;
            lockedUser.LockoutEnd = lockedAt.AddMinutes(30);
            lockedUser.UpdatedAt = lockedAt;
        }

        // 3. Leave applications and decisions.
        var leaves = await _db.LeaveApplications.Include(l => l.LeaveType).OrderBy(l => l.Id).ToListAsync(ct);
        foreach (var l in leaves)
        {
            if (userByEmployee.TryGetValue(l.EmployeeId, out var applicant))
                Log(applicant, l.AppliedAt, "LEAVE_APPLIED", "LeaveApplication", l.Id.ToString(),
                    new { LeaveType = l.LeaveType.Code, l.StartDate, l.EndDate, l.TotalDays });
            if (l.DecidedAt is { } decided && l.ApprovedById is { } approverId && userByEmployee.TryGetValue(approverId, out var approver))
                Log(approver, decided, l.Status == "Approved" ? "LEAVE_APPROVED" : "LEAVE_REJECTED", "LeaveApplication", l.Id.ToString(),
                    new { LeaveType = l.LeaveType.Code, l.StartDate, l.EndDate, l.TotalDays, l.Status });
        }

        // 4. Manual attendance entries keyed in by HR officers.
        var manual = await _db.AttendanceRecords.Where(a => a.Source == "Manual")
            .Select(a => new { a.Id, a.EmployeeId, a.AttendanceDate, a.InTime, a.OutTime, a.CreatedAt })
            .OrderBy(a => a.Id).ToListAsync(ct);
        foreach (var (a, i) in manual.Select((a, i) => (a, i)))
            Log(hrOfficers[i % hrOfficers.Count], a.CreatedAt, "ATTENDANCE_MANUAL_ENTRY", "AttendanceRecord", a.Id.ToString(),
                new { a.EmployeeId, a.AttendanceDate, InTime = a.InTime?.ToString("HH:mm:ss"), OutTime = a.OutTime?.ToString("HH:mm:ss") });

        // 5. Employee record maintenance (descriptive only — no data was changed by these sample entries).
        var employeeIds = userByEmployee.Keys.OrderBy(x => x).ToList();
        string[] fields = { "PhoneNumber", "Address", "EmergencyContact", "BankAccount", "WorkLocation" };
        for (var n = 0; n < 24; n++)
        {
            var day = SampleStart.AddDays(rng.Next(0, SampleEnd.DayNumber - SampleStart.DayNumber));
            if (!IsWorkingDay(day, holidays)) day = day.AddDays(day.DayOfWeek == DayOfWeek.Saturday ? 2 : 1);
            var by = hrOfficers[rng.Next(hrOfficers.Count)];
            Log(by, SriLankaTime.At(day, new TimeOnly(rng.Next(10, 17), rng.Next(0, 60))), "EMPLOYEE_UPDATED", "Employee",
                employeeIds[rng.Next(employeeIds.Count)].ToString(),
                new { Field = fields[rng.Next(fields.Length)], Note = "Updated at employee's request (sample)" });
        }

        // 6. Weekly attendance report (Mondays) and monthly payroll processing.
        foreach (var date in EachDay(SampleStart, SampleEnd).Where(d => d.DayOfWeek == DayOfWeek.Monday))
        {
            var from = date.AddDays(-7);
            Log(portalOfficer, SriLankaTime.At(date, new TimeOnly(10, rng.Next(0, 30))), "REPORT_GENERATED", "Report",
                $"ATT-WEEKLY-{from:yyyyMMdd}",
                new { Report = "Weekly attendance summary", From = from, To = date.AddDays(-1), Format = "xlsx" });
        }
        foreach (var month in new[] { 9, 10, 11 })
        {
            var at = new DateTimeOffset(2026, month, DateTime.DaysInMonth(2026, month), 16, 30, 0, SriLankaTime.Offset);
            Log(hrManager, at, "PAYROLL_PROCESSED", "PayrollSummary", $"2026-{month:00}", new { Year = 2026, Month = month });
        }

        // Keep user login fields consistent with the audit history.
        foreach (var g in logs.Where(l => l.Action == "LOGIN_SUCCESS").GroupBy(l => l.UserId!.Value))
        {
            var u = users.Single(x => x.Id == g.Key);
            u.LastLoginAt ??= g.Max(l => l.Timestamp);
        }

        _db.ChangeTracker.AutoDetectChangesEnabled = false;
        _db.AuditLogs.AddRange(logs.OrderBy(l => l.Timestamp));
        _db.ChangeTracker.DetectChanges();
        await SaveAsync($"AuditLogs ({logs.Count}) + user login fields", ct);
        _db.ChangeTracker.AutoDetectChangesEnabled = true;
    }

    /// <summary>Fixed sample LAN address per user, by work location.</summary>
    private static string IpFor(User u)
    {
        if (u.Employee is null) return $"192.168.10.{5 + u.Id % 10}";
        var subnet = u.Employee.WorkLocation switch
        {
            "Kandy Branch" => 20,
            "Galle Branch" => 30,
            _ => 10,
        };
        return $"192.168.{subnet}.{20 + u.Employee.Id}";
    }
}
