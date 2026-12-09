using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services;

public sealed class OrganizationService : IOrganizationService
{
    private readonly HRDbContext _db;

    public OrganizationService(HRDbContext db) => _db = db;

    public async Task<IReadOnlyList<DesignationDto>> GetDesignationsAsync(int? departmentId, CancellationToken ct) =>
        await _db.Designations.AsNoTracking()
            .Where(d => departmentId == null || d.DepartmentId == departmentId)
            .OrderBy(d => d.Department.Name).ThenBy(d => d.Grade).ThenBy(d => d.Title)
            .Select(d => new DesignationDto(d.Id, d.Title, d.Grade, d.DepartmentId, d.Department.Name, d.IsActive, d.Employees.Count))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ShiftDto>> GetShiftsAsync(CancellationToken ct) =>
        await _db.Shifts.AsNoTracking()
            .OrderBy(s => s.StartTime)
            .Select(s => new ShiftDto(s.Id, s.Name, s.StartTime, s.EndTime, s.BreakMinutes, s.GraceMinutes, s.IsActive, s.Employees.Count))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<HolidayDto>> GetHolidaysAsync(int? year, CancellationToken ct) =>
        await _db.Holidays.AsNoTracking()
            .Where(h => year == null || h.HolidayDate.Year == year)
            .OrderBy(h => h.HolidayDate)
            .Select(h => new HolidayDto(h.Id, h.HolidayDate, h.Name, h.HolidayType, h.Description))
            .ToListAsync(ct);

    public Task<PagedResult<EmployeeDocumentDto>> GetDocumentsAsync(DocumentQuery q, CancellationToken ct)
    {
        var query = _db.EmployeeDocuments.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q.DocumentType)) query = query.Where(d => d.DocumentType == q.DocumentType);
        if (q.Term() is { } s)
            query = query.Where(d => d.FileName.Contains(s) || d.Employee.EmployeeCode.Contains(s) ||
                                     d.Employee.FirstName.Contains(s) || d.Employee.LastName.Contains(s));

        query = q.SortBy?.ToLowerInvariant() switch
        {
            "uploaded" => q.Desc() ? query.OrderByDescending(d => d.CreatedAt) : query.OrderBy(d => d.CreatedAt),
            "type" => q.Desc() ? query.OrderByDescending(d => d.DocumentType) : query.OrderBy(d => d.DocumentType),
            _ => q.Desc() ? query.OrderByDescending(d => d.Employee.EmployeeCode) : query.OrderBy(d => d.Employee.EmployeeCode),
        };

        return query.Select(d => new EmployeeDocumentDto(d.Id,
                new EmployeeRefDto(d.Employee.Id, d.Employee.EmployeeCode, d.Employee.FirstName + " " + d.Employee.LastName, d.Employee.Department.Name),
                d.DocumentType, d.FileName, d.ContentType, d.FileSizeBytes, d.CreatedAt))
            .ToPagedAsync(q, ct);
    }
}
