using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services;

/// <summary>Payroll, HR policies, performance, training and disciplinary records (read-only).</summary>
public sealed class HrOperationsService : IHrOperationsService
{
    private readonly HRDbContext _db;

    public HrOperationsService(HRDbContext db) => _db = db;

    // ------------------------------------------------------------------ payroll

    public Task<PagedResult<PayrollDto>> GetPayrollAsync(PayrollQuery q, CancellationToken ct)
    {
        var query = _db.PayrollSummaries.AsNoTracking();
        if (q.Year is { } y) query = query.Where(p => p.PayYear == y);
        if (q.Month is { } m) query = query.Where(p => p.PayMonth == m);
        if (q.DepartmentId is { } d) query = query.Where(p => p.Employee.DepartmentId == d);
        if (q.Term() is { } s)
            query = query.Where(p => p.Employee.EmployeeCode.Contains(s) || p.Employee.FirstName.Contains(s) || p.Employee.LastName.Contains(s));

        query = q.SortBy?.ToLowerInvariant() switch
        {
            "gross" => q.Desc() ? query.OrderByDescending(p => p.GrossSalary) : query.OrderBy(p => p.GrossSalary),
            "net" => q.Desc() ? query.OrderByDescending(p => p.NetSalary) : query.OrderBy(p => p.NetSalary),
            "period" => q.Desc() ? query.OrderByDescending(p => p.PayYear).ThenByDescending(p => p.PayMonth) : query.OrderBy(p => p.PayYear).ThenBy(p => p.PayMonth),
            _ => q.Desc() ? query.OrderByDescending(p => p.Employee.EmployeeCode).ThenByDescending(p => p.PayMonth)
                          : query.OrderBy(p => p.Employee.EmployeeCode).ThenByDescending(p => p.PayMonth),
        };

        return query.Select(p => new PayrollDto(p.Id,
                new EmployeeRefDto(p.Employee.Id, p.Employee.EmployeeCode, p.Employee.FirstName + " " + p.Employee.LastName, p.Employee.Department.Name),
                p.PayYear, p.PayMonth, p.BasicSalary, p.Allowances, p.OvertimePay, p.GrossSalary, p.EpfEmployee, p.EpfEmployer, p.Etf,
                p.OtherDeductions, p.NetSalary))
            .ToPagedAsync(q, ct);
    }

    public async Task<PayrollSummaryDto> GetPayrollSummaryAsync(int? year, int? month, int? departmentId, CancellationToken ct)
    {
        var periods = await _db.PayrollSummaries.Select(p => new { p.PayYear, p.PayMonth }).Distinct()
            .OrderByDescending(p => p.PayYear).ThenByDescending(p => p.PayMonth)
            .Select(p => new PayrollPeriodDto(p.PayYear, p.PayMonth)).ToListAsync(ct);

        var query = _db.PayrollSummaries.AsNoTracking();
        if (year is { } y) query = query.Where(p => p.PayYear == y);
        if (month is { } m) query = query.Where(p => p.PayMonth == m);
        if (departmentId is { } d) query = query.Where(p => p.Employee.DepartmentId == d);

        var t = await query.GroupBy(_ => 1).Select(g => new
        {
            Employees = g.Select(p => p.EmployeeId).Distinct().Count(),
            Gross = g.Sum(p => p.GrossSalary), Net = g.Sum(p => p.NetSalary), EpfE = g.Sum(p => p.EpfEmployee),
            EpfR = g.Sum(p => p.EpfEmployer), Etf = g.Sum(p => p.Etf), Ot = g.Sum(p => p.OvertimePay),
        }).FirstOrDefaultAsync(ct);

        return t is null
            ? new PayrollSummaryDto(year, month, 0, 0, 0, 0, 0, 0, 0, periods)
            : new PayrollSummaryDto(year, month, t.Employees, t.Gross, t.Net, t.EpfE, t.EpfR, t.Etf, t.Ot, periods);
    }

    // ------------------------------------------------------------------ policies

    public async Task<IReadOnlyList<PolicyListItemDto>> GetPoliciesAsync(int? categoryId, string? search, CancellationToken ct)
    {
        var query = _db.HRPolicies.AsNoTracking();
        if (categoryId is { } c) query = query.Where(p => p.CategoryId == c);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(p => p.Title.Contains(s) || p.PolicyCode.Contains(s) || p.Content.Contains(s));
        }
        return await query.OrderBy(p => p.PolicyCode)
            .Select(p => new PolicyListItemDto(p.Id, p.PolicyCode, p.Title, p.CategoryId, p.Category.Name, p.EffectiveDate,
                p.CurrentVersion, p.ApprovalStatus, p.IsSample))
            .ToListAsync(ct);
    }

    public Task<PolicyDetailDto?> GetPolicyAsync(int id, CancellationToken ct) =>
        _db.HRPolicies.AsNoTracking().Where(p => p.Id == id)
            .Select(p => new PolicyDetailDto(p.Id, p.PolicyCode, p.Title, p.Category.Name, p.Content, p.EffectiveDate, p.CurrentVersion,
                p.ApprovalStatus, p.SourceDocument, p.IsSample,
                p.Versions.OrderByDescending(v => v.CreatedAt)
                    .Select(v => new PolicyVersionDto(v.Id, v.VersionNumber, v.EffectiveDate, v.ApprovalStatus, v.ChangeSummary, v.CreatedAt))
                    .ToList()))
            .FirstOrDefaultAsync(ct);

    // ------------------------------------------------------------------ performance & training

    public Task<PagedResult<PerformanceReviewDto>> GetReviewsAsync(ReviewQuery q, CancellationToken ct)
    {
        var query = _db.PerformanceReviews.AsNoTracking();
        if (q.DepartmentId is { } d) query = query.Where(r => r.Employee.DepartmentId == d);
        if (!string.IsNullOrWhiteSpace(q.Status)) query = query.Where(r => r.Status == q.Status);
        if (q.Term() is { } s)
            query = query.Where(r => r.Employee.EmployeeCode.Contains(s) || r.Employee.FirstName.Contains(s) || r.Employee.LastName.Contains(s));

        query = q.SortBy?.ToLowerInvariant() switch
        {
            "rating" => q.Desc() ? query.OrderByDescending(r => r.Rating).ThenBy(r => r.Employee.EmployeeCode) : query.OrderBy(r => r.Rating).ThenBy(r => r.Employee.EmployeeCode),
            _ => q.Desc() ? query.OrderByDescending(r => r.Employee.EmployeeCode) : query.OrderBy(r => r.Employee.EmployeeCode),
        };

        return query.Select(r => new PerformanceReviewDto(r.Id,
                new EmployeeRefDto(r.Employee.Id, r.Employee.EmployeeCode, r.Employee.FirstName + " " + r.Employee.LastName, r.Employee.Department.Name),
                r.Reviewer != null ? r.Reviewer.FirstName + " " + r.Reviewer.LastName : null,
                r.ReviewPeriodStart, r.ReviewPeriodEnd, r.Rating, r.Comments, r.Status))
            .ToPagedAsync(q, ct);
    }

    public Task<PagedResult<TrainingRecordDto>> GetTrainingAsync(TrainingQuery q, CancellationToken ct)
    {
        var query = _db.TrainingRecords.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q.Status)) query = query.Where(t => t.Status == q.Status);
        if (q.DepartmentId is { } d) query = query.Where(t => t.Employee.DepartmentId == d);
        if (q.Term() is { } s)
            query = query.Where(t => t.TrainingTitle.Contains(s) || t.Employee.EmployeeCode.Contains(s) ||
                                     t.Employee.FirstName.Contains(s) || t.Employee.LastName.Contains(s));

        query = q.SortBy?.ToLowerInvariant() switch
        {
            "employee" => q.Desc() ? query.OrderByDescending(t => t.Employee.EmployeeCode) : query.OrderBy(t => t.Employee.EmployeeCode),
            "title" => q.Desc() ? query.OrderByDescending(t => t.TrainingTitle) : query.OrderBy(t => t.TrainingTitle),
            _ => q.Desc() || q.SortBy is null ? query.OrderByDescending(t => t.StartDate).ThenBy(t => t.Id) : query.OrderBy(t => t.StartDate).ThenBy(t => t.Id),
        };

        return query.Select(t => new TrainingRecordDto(t.Id,
                new EmployeeRefDto(t.Employee.Id, t.Employee.EmployeeCode, t.Employee.FirstName + " " + t.Employee.LastName, t.Employee.Department.Name),
                t.TrainingTitle, t.Provider, t.StartDate, t.EndDate, t.Status, t.Score, t.CertificateIssued))
            .ToPagedAsync(q, ct);
    }

    // ------------------------------------------------------------------ disciplinary

    public Task<PagedResult<DisciplinaryRecordDto>> GetDisciplinaryAsync(DisciplinaryQuery q, CancellationToken ct)
    {
        var query = _db.DisciplinaryRecords.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q.Status)) query = query.Where(r => r.Status == q.Status);
        if (!string.IsNullOrWhiteSpace(q.Category)) query = query.Where(r => r.Category == q.Category);
        if (q.Term() is { } s)
            query = query.Where(r => r.CaseNumber.Contains(s) || r.Employee.EmployeeCode.Contains(s) ||
                                     r.Employee.FirstName.Contains(s) || r.Employee.LastName.Contains(s));

        query = q.Desc() || q.SortBy is null
            ? query.OrderByDescending(r => r.IncidentDate).ThenByDescending(r => r.Id)
            : query.OrderBy(r => r.IncidentDate).ThenBy(r => r.Id);

        return query.Select(r => new DisciplinaryRecordDto(r.Id, r.CaseNumber,
                new EmployeeRefDto(r.Employee.Id, r.Employee.EmployeeCode, r.Employee.FirstName + " " + r.Employee.LastName, r.Employee.Department.Name),
                r.IncidentDate, r.Category, r.Description, r.ActionTaken, r.Status,
                r.IssuedBy != null ? r.IssuedBy.FirstName + " " + r.IssuedBy.LastName : null, r.ClosedDate))
            .ToPagedAsync(q, ct);
    }
}
