using HRManagement.API.Configuration;
using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HRManagement.API.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly HRDbContext _db;
    private readonly AttendanceOptions _attendance;

    public DashboardService(HRDbContext db, IOptions<AttendanceOptions> attendance)
    {
        _db = db;
        _attendance = attendance.Value;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var totalEmployees = await _db.Employees.CountAsync(e => e.EmploymentStatus == "Active", ct);
        var totalDepartments = await _db.Departments.CountAsync(d => d.IsActive, ct);
        var pendingLeave = await _db.LeaveApplications.CountAsync(l => l.Status == "Pending", ct);

        var headcount = await _db.Departments.AsNoTracking()
            .OrderByDescending(d => d.Employees.Count)
            .Select(d => new DepartmentHeadcountDto(d.Name, d.Employees.Count))
            .ToListAsync(ct);

        // Most recent date (up to today, Asia/Colombo) that has attendance data.
        var today = SriLankaTime.Today;
        var latestDate = await _db.AttendanceRecords
            .Where(a => a.AttendanceDate <= today && a.AttendanceStatus.Code != "HOLIDAY" && a.AttendanceStatus.Code != "WEEKEND")
            .MaxAsync(a => (DateOnly?)a.AttendanceDate, ct);

        AttendanceDaySummaryDto? day = null;
        if (latestDate is { } date)
        {
            var cutoff = _attendance.Cutoff;
            var counts = await _db.AttendanceRecords.AsNoTracking()
                .Where(a => a.AttendanceDate == date)
                .GroupBy(a => a.AttendanceStatus.Code)
                .Select(g => new { Code = g.Key, Count = g.Select(x => x.EmployeeId).Distinct().Count() })
                .ToDictionaryAsync(x => x.Code, x => x.Count, ct);

            var beforeCutoff = await _db.AttendanceRecords.AsNoTracking()
                .Where(a => a.AttendanceDate == date && a.InTime != null && a.InTime < cutoff && !a.IsSuspicious)
                .Select(a => a.EmployeeId).Distinct().CountAsync(ct);

            int C(string code) => counts.TryGetValue(code, out var n) ? n : 0;
            day = new AttendanceDaySummaryDto(
                C("PRESENT"), C("LATE"), C("ABSENT"), C("LEAVE"), C("HALF_DAY"),
                C("MISSING_IN") + C("MISSING_OUT"), beforeCutoff, cutoff);
        }

        return new DashboardSummaryDto(totalEmployees, totalDepartments, pendingLeave, latestDate, day, headcount);
    }
}
