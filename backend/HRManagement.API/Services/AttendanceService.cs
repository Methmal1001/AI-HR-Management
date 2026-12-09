using HRManagement.API.Configuration;
using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Entities;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services;

public sealed class AttendanceService : IAttendanceService
{
    private readonly HRDbContext _db;

    public AttendanceService(HRDbContext db) => _db = db;

    /// <summary>
    /// When no range is given, the last 7 days up to the latest date (not after today, Asia/Colombo) that has data.
    /// </summary>
    private async Task<(DateOnly? From, DateOnly? To)> ResolveRangeAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (from is not null && to is not null) return (from, to);
        var today = SriLankaTime.Today;
        var latest = await _db.AttendanceRecords.Where(a => a.AttendanceDate <= today).MaxAsync(a => (DateOnly?)a.AttendanceDate, ct);
        var end = to ?? latest;
        if (end is null) return (from, to);
        return (from ?? end.Value.AddDays(-6), end);
    }

    private IQueryable<AttendanceRecord> Filter(AttendanceQuery q, DateOnly? from, DateOnly? to)
    {
        var query = _db.AttendanceRecords.AsNoTracking();
        if (from is { } f) query = query.Where(a => a.AttendanceDate >= f);
        if (to is { } t) query = query.Where(a => a.AttendanceDate <= t);
        if (q.DepartmentId is { } d) query = query.Where(a => a.Employee.DepartmentId == d);
        if (q.SuspiciousOnly) query = query.Where(a => a.IsSuspicious);
        if (q.Term() is { } s)
            query = query.Where(a => a.Employee.EmployeeCode.Contains(s) || a.Employee.FirstName.Contains(s) || a.Employee.LastName.Contains(s));
        return query;
    }

    public async Task<PagedResult<AttendanceRecordDto>> GetRecordsAsync(AttendanceQuery q, CancellationToken ct)
    {
        var (from, to) = await ResolveRangeAsync(q.From, q.To, ct);
        var query = Filter(q, from, to);
        if (!string.IsNullOrWhiteSpace(q.Status)) query = query.Where(a => a.AttendanceStatus.Code == q.Status);

        query = q.SortBy?.ToLowerInvariant() switch
        {
            "employee" => q.Desc() ? query.OrderByDescending(a => a.Employee.EmployeeCode).ThenByDescending(a => a.AttendanceDate)
                                   : query.OrderBy(a => a.Employee.EmployeeCode).ThenByDescending(a => a.AttendanceDate),
            "intime" => q.Desc() ? query.OrderByDescending(a => a.InTime) : query.OrderBy(a => a.InTime),
            "status" => q.Desc() ? query.OrderByDescending(a => a.AttendanceStatus.Name) : query.OrderBy(a => a.AttendanceStatus.Name),
            _ => q.Desc() || q.SortBy is null
                ? query.OrderByDescending(a => a.AttendanceDate).ThenBy(a => a.Employee.EmployeeCode).ThenBy(a => a.Id)
                : query.OrderBy(a => a.AttendanceDate).ThenBy(a => a.Employee.EmployeeCode).ThenBy(a => a.Id),
        };

        return await query.Select(a => new AttendanceRecordDto(a.Id, a.AttendanceDate,
                new EmployeeRefDto(a.Employee.Id, a.Employee.EmployeeCode, a.Employee.FirstName + " " + a.Employee.LastName, a.Employee.Department.Name),
                a.InTime, a.OutTime, a.BreakMinutes, a.WorkMinutes, a.AttendanceStatus.Code, a.AttendanceStatus.Name, a.Shift.Name,
                a.Source, a.IsSuspicious, a.Remarks))
            .ToPagedAsync(q, ct);
    }

    public async Task<AttendanceSummaryDto> GetSummaryAsync(AttendanceQuery q, CancellationToken ct)
    {
        var (from, to) = await ResolveRangeAsync(q.From, q.To, ct);
        var query = Filter(q, from, to);

        var counts = await query.GroupBy(a => a.AttendanceStatusId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var statuses = await _db.AttendanceStatuses.AsNoTracking().OrderBy(s => s.Id).ToListAsync(ct);
        var byStatus = statuses.Select(s => new StatusCountDto(s.Code, s.Name, counts.GetValueOrDefault(s.Id))).ToList();

        var suspicious = await query.CountAsync(a => a.IsSuspicious, ct);
        var first = await _db.AttendanceRecords.MinAsync(a => (DateOnly?)a.AttendanceDate, ct);
        var last = await _db.AttendanceRecords.MaxAsync(a => (DateOnly?)a.AttendanceDate, ct);

        return new AttendanceSummaryDto(from, to, first, last, counts.Values.Sum(), suspicious, byStatus);
    }
}
