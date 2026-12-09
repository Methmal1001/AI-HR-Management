using HRManagement.API.Configuration;
using HRManagement.API.Entities;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Data.Seed;

/// <summary>Sample disciplinary records and system settings (all fictional).</summary>
public sealed partial class DatabaseSeeder
{
    private static readonly (string Category, string Key, string Value, string Description)[] Settings =
    {
        ("Organization", "Organization.Name", "Sample Company (Pvt) Ltd", "Display name of the organisation (sample)."),
        ("Organization", "Organization.TimeZone", "Asia/Colombo", "Time zone for all HR dates and times (UTC+05:30)."),
        ("Organization", "Organization.WorkWeek", "Monday-Friday", "Standard working days."),
        ("Organization", "Organization.Currency", "LKR", "Currency for payroll figures."),
        ("Attendance", "Attendance.CutoffTime", "09:00", "Arrivals after this time are reported as late."),
        ("Attendance", "Attendance.GraceMinutes", "0", "Minutes after shift start still treated as on time."),
        ("Attendance", "Attendance.LateWarningThresholdPerMonth", "3", "Late arrivals per month that trigger a manager review."),
        ("Attendance", "Attendance.HalfDayMinimumMinutes", "240", "Minimum worked minutes for a half day."),
        ("Leave", "Leave.MinimumNoticeDays", "7", "Advance notice required for annual leave."),
        ("Leave", "Leave.MaxConsecutiveCasualDays", "2", "Maximum consecutive casual leave days."),
        ("Leave", "Leave.CarryForwardMaxDays", "5", "Annual leave days that may be carried into the next year."),
        ("Payroll", "Payroll.EpfEmployeePercent", "8", "Employee EPF contribution (% of basic salary)."),
        ("Payroll", "Payroll.EpfEmployerPercent", "12", "Employer EPF contribution (% of basic salary)."),
        ("Payroll", "Payroll.EtfPercent", "3", "Employer ETF contribution (% of basic salary)."),
        ("Payroll", "Payroll.PayDay", "Last calendar day of the month", "When salaries are paid."),
        ("Security", "Security.MaxFailedLogins", "5", "Failed logins before the account is locked."),
        ("Security", "Security.LockoutMinutes", "30", "Account lockout duration."),
        ("Security", "Security.PasswordMinLength", "10", "Minimum password length."),
        ("Security", "Security.SessionTimeoutMinutes", "30", "Idle time before the user must sign in again."),
        ("Reports", "Reports.DefaultFormat", "xlsx", "Default export format for HR reports."),
        ("Reports", "Reports.RetentionDays", "90", "Days generated report files are kept on the server."),
        ("AI", "AI.Provider", "Ollama (local) - planned", "Local AI provider for the HR assistant (later phase)."),
        ("AI", "AI.Enabled", "false", "Whether the AI HR assistant is enabled."),
    };

    private async Task SeedSystemSettingsAsync(CancellationToken ct)
    {
        var existing = (await _db.SystemSettings.Select(s => s.Key).ToListAsync(ct)).ToHashSet();
        foreach (var s in Settings.Where(s => !existing.Contains(s.Key)))
            _db.SystemSettings.Add(new SystemSetting
            {
                Category = s.Category, Key = s.Key, Value = s.Value, Description = s.Description,
                CreatedAt = _seedTimestamp, UpdatedAt = _seedTimestamp,
            });
        await SaveAsync("SystemSettings", ct);
    }

    /// <summary>
    /// Disciplinary cases: attendance warnings for the habitually-late employees (consistent with their
    /// attendance records) plus a few conduct / policy / safety cases. Only generated when the table is empty.
    /// </summary>
    private async Task SeedDisciplinaryRecordsAsync(CancellationToken ct)
    {
        if (await _db.DisciplinaryRecords.AnyAsync(ct)) return;
        var employees = await _db.Employees.ToDictionaryAsync(e => e.EmployeeCode, ct);
        var hrManager = await _db.Employees.Where(e => e.Designation.Title == "HR Manager").Select(e => (int?)e.Id).FirstOrDefaultAsync(ct);

        var cases = new (string Emp, DateOnly Date, string Category, string Description, string Action, string Status, DateOnly? Closed)[]
        {
            ("EMP0012", new(2026, 10, 2), "Attendance", "Late arrival on 11 days in September 2026 (sample).", "Verbal Warning", "Closed", new(2026, 10, 9)),
            ("EMP0012", new(2026, 11, 4), "Attendance", "Continued late arrivals in October 2026 after verbal warning (sample).", "Written Warning", "Under Review", null),
            ("EMP0019", new(2026, 10, 2), "Attendance", "Late arrival on 9 days in September 2026 (sample).", "Counselling", "Closed", new(2026, 10, 6)),
            ("EMP0027", new(2026, 10, 3), "Attendance", "Repeated late arrivals in September 2026 (sample).", "Verbal Warning", "Closed", new(2026, 10, 10)),
            ("EMP0027", new(2026, 12, 2), "Attendance", "Repeated late arrivals in November 2026 (sample).", "Written Warning", "Open", null),
            ("EMP0033", new(2026, 11, 5), "Attendance", "Late arrival on 13 days in October 2026 (sample).", "Verbal Warning", "Open", null),
            ("EMP0041", new(2026, 11, 5), "Attendance", "Late arrival on 13 days in October 2026 (sample).", "Counselling", "Closed", new(2026, 11, 12)),
            ("EMP0023", new(2026, 9, 18), "Policy Breach", "Shared a system password with a colleague (sample).", "Written Warning", "Closed", new(2026, 9, 30)),
            ("EMP0036", new(2026, 10, 21), "Conduct", "Unprofessional language towards a customer (sample).", "Verbal Warning", "Closed", new(2026, 10, 28)),
            ("EMP0029", new(2026, 11, 13), "Safety", "Did not wear required safety equipment in the warehouse (sample).", "Counselling", "Closed", new(2026, 11, 14)),
            ("EMP0047", new(2026, 11, 26), "Policy Breach", "Copied customer data to a personal USB drive (sample).", "Final Written Warning", "Under Review", null),
            ("EMP0016", new(2026, 12, 3), "Performance", "Missed agreed project deadlines twice (sample).", "No Action", "Open", null),
        };

        var seq = new Dictionary<int, int>();
        foreach (var c in cases.OrderBy(c => c.Date))
        {
            if (!employees.TryGetValue(c.Emp, out var emp)) continue;
            seq[c.Date.Year] = seq.GetValueOrDefault(c.Date.Year) + 1;
            var created = SriLankaTime.At(c.Date, new TimeOnly(14, 0));
            var updated = c.Closed is { } closed ? SriLankaTime.At(closed, new TimeOnly(16, 0)) : created;
            _db.DisciplinaryRecords.Add(new DisciplinaryRecord
            {
                CaseNumber = $"DIS-{c.Date.Year}-{seq[c.Date.Year]:000}",
                EmployeeId = emp.Id,
                IncidentDate = c.Date,
                Category = c.Category,
                Description = c.Description,
                ActionTaken = c.Action,
                Status = c.Status,
                IssuedById = c.Category == "Attendance" ? emp.ReportingManagerId ?? hrManager : hrManager,
                ClosedDate = c.Closed,
                CreatedAt = created,
                UpdatedAt = updated,
            });
        }
        await SaveAsync("DisciplinaryRecords", ct);
    }
}
