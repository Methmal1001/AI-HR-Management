using HRManagement.API.Configuration;
using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services;

public sealed class LeaveService : ILeaveService
{
    private readonly HRDbContext _db;

    public LeaveService(HRDbContext db) => _db = db;

    public Task<PagedResult<LeaveApplicationDto>> GetApplicationsAsync(LeaveApplicationQuery q, CancellationToken ct)
    {
        var query = _db.LeaveApplications.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q.Status)) query = query.Where(l => l.Status == q.Status);
        if (q.LeaveTypeId is { } t) query = query.Where(l => l.LeaveTypeId == t);
        if (q.DepartmentId is { } d) query = query.Where(l => l.Employee.DepartmentId == d);
        if (q.Term() is { } s)
            query = query.Where(l => l.Employee.EmployeeCode.Contains(s) || l.Employee.FirstName.Contains(s) || l.Employee.LastName.Contains(s));

        query = q.SortBy?.ToLowerInvariant() switch
        {
            "employee" => q.Desc() ? query.OrderByDescending(l => l.Employee.EmployeeCode) : query.OrderBy(l => l.Employee.EmployeeCode),
            "applied" => q.Desc() ? query.OrderByDescending(l => l.AppliedAt) : query.OrderBy(l => l.AppliedAt),
            "status" => q.Desc() ? query.OrderByDescending(l => l.Status) : query.OrderBy(l => l.Status),
            _ => q.Desc() || q.SortBy is null ? query.OrderByDescending(l => l.StartDate).ThenBy(l => l.Id) : query.OrderBy(l => l.StartDate).ThenBy(l => l.Id),
        };

        return query.Select(l => new LeaveApplicationDto(l.Id,
                new EmployeeRefDto(l.Employee.Id, l.Employee.EmployeeCode, l.Employee.FirstName + " " + l.Employee.LastName, l.Employee.Department.Name),
                l.LeaveType.Name, l.StartDate, l.EndDate, l.TotalDays, l.Reason, l.Status,
                l.ApprovedBy != null ? l.ApprovedBy.FirstName + " " + l.ApprovedBy.LastName : null, l.AppliedAt, l.DecidedAt))
            .ToPagedAsync(q, ct);
    }

    public Task<PagedResult<LeaveBalanceDto>> GetBalancesAsync(LeaveBalanceQuery q, CancellationToken ct)
    {
        var year = q.Year ?? SriLankaTime.Today.Year;
        var query = _db.LeaveBalances.AsNoTracking().Where(b => b.Year == year);
        if (q.LeaveTypeId is { } t) query = query.Where(b => b.LeaveTypeId == t);
        if (q.DepartmentId is { } d) query = query.Where(b => b.Employee.DepartmentId == d);
        if (q.Term() is { } s)
            query = query.Where(b => b.Employee.EmployeeCode.Contains(s) || b.Employee.FirstName.Contains(s) || b.Employee.LastName.Contains(s));

        query = q.SortBy?.ToLowerInvariant() switch
        {
            "remaining" => q.Desc() ? query.OrderByDescending(b => b.EntitledDays - b.UsedDays) : query.OrderBy(b => b.EntitledDays - b.UsedDays),
            "used" => q.Desc() ? query.OrderByDescending(b => b.UsedDays) : query.OrderBy(b => b.UsedDays),
            _ => q.Desc() ? query.OrderByDescending(b => b.Employee.EmployeeCode).ThenBy(b => b.LeaveType.Name)
                          : query.OrderBy(b => b.Employee.EmployeeCode).ThenBy(b => b.LeaveType.Name),
        };

        return query.Select(b => new LeaveBalanceDto(b.Id,
                new EmployeeRefDto(b.Employee.Id, b.Employee.EmployeeCode, b.Employee.FirstName + " " + b.Employee.LastName, b.Employee.Department.Name),
                b.LeaveType.Name, b.Year, b.EntitledDays, b.UsedDays, b.EntitledDays - b.UsedDays))
            .ToPagedAsync(q, ct);
    }

    public async Task<LeaveSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var year = SriLankaTime.Today.Year;
        var byStatus = await _db.LeaveApplications.GroupBy(l => l.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var days = await _db.LeaveApplications.Where(l => l.Status == "Approved" && l.StartDate.Year == year)
            .SumAsync(l => (decimal?)l.TotalDays, ct) ?? 0m;
        var types = await _db.LeaveTypes.AsNoTracking().OrderBy(t => t.Id)
            .Select(t => new LeaveTypeDto(t.Id, t.Code, t.Name, t.AnnualEntitlementDays, t.IsPaid, t.RequiresDocument))
            .ToListAsync(ct);
        return new LeaveSummaryDto(byStatus.GetValueOrDefault("Pending"), byStatus.GetValueOrDefault("Approved"),
            byStatus.GetValueOrDefault("Rejected"), days, types);
    }
}
