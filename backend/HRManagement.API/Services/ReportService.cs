using HRManagement.API.Configuration;
using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services;

/// <summary>HR reports computed from attendance, leave and employee data.</summary>
public sealed class ReportService : IReportService
{
    private static readonly string[] WorkedCodes = { "PRESENT", "LATE", "HALF_DAY", "MISSING_IN", "MISSING_OUT" };
    private readonly HRDbContext _db;

    public ReportService(HRDbContext db) => _db = db;

    public async Task<ReportPeriodsDto> GetPeriodsAsync(CancellationToken ct)
    {
        var months = await _db.AttendanceRecords.Select(a => new { a.AttendanceDate.Year, a.AttendanceDate.Month }).Distinct()
            .OrderByDescending(x => x.Year).ThenByDescending(x => x.Month)
            .Select(x => new PayrollPeriodDto(x.Year, x.Month)).ToListAsync(ct);
        var first = await _db.AttendanceRecords.MinAsync(a => (DateOnly?)a.AttendanceDate, ct);
        var last = await _db.AttendanceRecords.MaxAsync(a => (DateOnly?)a.AttendanceDate, ct);
        return new ReportPeriodsDto(months, first, last);
    }

    public async Task<MonthlyAttendanceReportDto> GetMonthlyAttendanceAsync(int year, int month, CancellationToken ct)
    {
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);

        var rows = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.AttendanceDate >= start && a.AttendanceDate <= end)
            .GroupBy(a => new { Department = a.Employee.Department.Name, a.AttendanceStatus.Code })
            .Select(g => new { g.Key.Department, g.Key.Code, Count = g.Count(), Suspicious = g.Count(x => x.IsSuspicious) })
            .ToListAsync(ct);

        var headcount = await _db.Departments.AsNoTracking().Select(d => new { d.Name, Count = d.Employees.Count })
            .ToDictionaryAsync(d => d.Name, d => d.Count, ct);
        var holidays = await _db.Holidays.Where(h => h.HolidayDate >= start && h.HolidayDate <= end).Select(h => h.HolidayDate).ToListAsync(ct);
        var lastData = await _db.AttendanceRecords.Where(a => a.AttendanceDate <= end).MaxAsync(a => (DateOnly?)a.AttendanceDate, ct) ?? end;
        var workingDays = 0;
        for (var d = start; d <= end && d <= lastData; d = d.AddDays(1))
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(d)) workingDays++;

        var result = headcount.Keys.OrderBy(n => n).Select(dept =>
        {
            int C(string code) => rows.Where(r => r.Department == dept && r.Code == code).Sum(r => r.Count);
            var present = C("PRESENT");
            var late = C("LATE");
            var punctuality = present + late == 0 ? 0m : Math.Round(present * 100m / (present + late), 1);
            return new DepartmentAttendanceRowDto(dept, headcount[dept], present, late, C("ABSENT"), C("LEAVE"), C("HALF_DAY"),
                C("MISSING_IN") + C("MISSING_OUT"), rows.Where(r => r.Department == dept).Sum(r => r.Suspicious), punctuality);
        }).ToList();

        return new MonthlyAttendanceReportDto(year, month, workingDays, result);
    }

    public async Task<IReadOnlyList<LateArrivalRowDto>> GetLateArrivalsAsync(DateOnly? from, DateOnly? to, int top, CancellationToken ct)
    {
        var end = to ?? await _db.AttendanceRecords.MaxAsync(a => (DateOnly?)a.AttendanceDate, ct) ?? SriLankaTime.Today;
        var start = from ?? end.AddDays(-29);

        var records = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.AttendanceDate >= start && a.AttendanceDate <= end && WorkedCodes.Contains(a.AttendanceStatus.Code))
            .Select(a => new
            {
                Employee = new EmployeeRefDto(a.Employee.Id, a.Employee.EmployeeCode, a.Employee.FirstName + " " + a.Employee.LastName, a.Employee.Department.Name),
                a.AttendanceDate, Code = a.AttendanceStatus.Code, a.InTime, ShiftStart = a.Shift.StartTime,
            })
            .ToListAsync(ct);

        return records.GroupBy(r => r.Employee.Id)
            .Select(g =>
            {
                var late = g.Where(r => r.Code == "LATE" && r.InTime != null).ToList();
                var worked = g.Select(r => r.AttendanceDate).Distinct().Count();
                var lateDays = late.Select(r => r.AttendanceDate).Distinct().Count();
                var avg = late.Count == 0 ? 0 : (int)Math.Round(late.Average(r => (r.InTime!.Value - r.ShiftStart).TotalMinutes));
                return new LateArrivalRowDto(g.First().Employee, lateDays, worked, worked == 0 ? 0 : Math.Round(lateDays * 100m / worked, 1), avg);
            })
            .Where(r => r.LateDays > 0)
            .OrderByDescending(r => r.LateDays).ThenByDescending(r => r.AverageMinutesLate)
            .Take(Math.Clamp(top, 1, 100))
            .ToList();
    }

    public async Task<IReadOnlyList<LeaveUsageRowDto>> GetLeaveUsageAsync(int year, CancellationToken ct) =>
        await _db.LeaveApplications.AsNoTracking()
            .Where(l => l.Status == "Approved" && l.StartDate.Year == year)
            .GroupBy(l => new { Department = l.Employee.Department.Name, LeaveType = l.LeaveType.Name })
            .OrderBy(g => g.Key.Department).ThenBy(g => g.Key.LeaveType)
            .Select(g => new LeaveUsageRowDto(g.Key.Department, g.Key.LeaveType, g.Count(), g.Sum(l => l.TotalDays)))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<HeadcountRowDto>> GetHeadcountAsync(CancellationToken ct) =>
        await _db.Employees.AsNoTracking()
            .Where(e => e.EmploymentStatus == "Active")
            .GroupBy(e => new { Department = e.Department.Name, e.EmploymentType, e.WorkLocation })
            .OrderBy(g => g.Key.Department).ThenBy(g => g.Key.EmploymentType).ThenBy(g => g.Key.WorkLocation)
            .Select(g => new HeadcountRowDto(g.Key.Department, g.Key.EmploymentType, g.Key.WorkLocation, g.Count()))
            .ToListAsync(ct);
}
