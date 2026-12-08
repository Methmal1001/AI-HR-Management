using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Entities;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services;

public sealed class EmployeeService : IEmployeeService
{
    private readonly HRDbContext _db;

    public EmployeeService(HRDbContext db) => _db = db;

    public async Task<PagedResult<EmployeeListItemDto>> GetEmployeesAsync(EmployeeQuery q, CancellationToken ct)
    {
        IQueryable<Employee> query = _db.Employees.AsNoTracking();

        if (q.DepartmentId is { } deptId)
            query = query.Where(e => e.DepartmentId == deptId);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            // Parameterised by EF Core — no string concatenation into SQL.
            query = query.Where(e =>
                e.EmployeeCode.Contains(s) || e.FirstName.Contains(s) || e.LastName.Contains(s) ||
                e.Email.Contains(s) || e.Designation.Title.Contains(s) || e.Department.Name.Contains(s));
        }

        var desc = string.Equals(q.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        query = (q.SortBy?.ToLowerInvariant()) switch
        {
            "name" => desc ? query.OrderByDescending(e => e.FirstName).ThenByDescending(e => e.LastName) : query.OrderBy(e => e.FirstName).ThenBy(e => e.LastName),
            "department" => desc ? query.OrderByDescending(e => e.Department.Name) : query.OrderBy(e => e.Department.Name),
            "designation" => desc ? query.OrderByDescending(e => e.Designation.Title) : query.OrderBy(e => e.Designation.Title),
            "joined" => desc ? query.OrderByDescending(e => e.DateOfJoining) : query.OrderBy(e => e.DateOfJoining),
            _ => desc ? query.OrderByDescending(e => e.EmployeeCode) : query.OrderBy(e => e.EmployeeCode),
        };

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .Select(e => new EmployeeListItemDto(
                e.Id, e.EmployeeCode, e.FirstName + " " + e.LastName, e.Email,
                e.Department.Name, e.Designation.Title, e.EmploymentType, e.EmploymentStatus, e.WorkLocation))
            .ToListAsync(ct);

        return new PagedResult<EmployeeListItemDto>(items, q.Page, q.PageSize, total);
    }

    public Task<EmployeeDetailDto?> GetEmployeeAsync(int id, CancellationToken ct) =>
        _db.Employees.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new EmployeeDetailDto(
                e.Id, e.EmployeeCode, e.FirstName, e.LastName, e.Email, e.PhoneNumber, e.Address,
                e.DateOfBirth, e.DateOfJoining, e.DepartmentId, e.Department.Name, e.DesignationId, e.Designation.Title,
                e.EmploymentType, e.EmploymentStatus, e.ReportingManagerId,
                e.ReportingManager != null ? e.ReportingManager.FirstName + " " + e.ReportingManager.LastName : null,
                e.WorkLocation, e.ShiftId, e.Shift.Name, e.CreatedAt, e.UpdatedAt))
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken ct) =>
        await _db.Departments.AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto(d.Id, d.Code, d.Name, d.Description, d.Employees.Count))
            .ToListAsync(ct);
}
