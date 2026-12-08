using HRManagement.API.DTOs;

namespace HRManagement.API.Interfaces;

public interface IEmployeeService
{
    Task<PagedResult<EmployeeListItemDto>> GetEmployeesAsync(EmployeeQuery query, CancellationToken ct);
    Task<EmployeeDetailDto?> GetEmployeeAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken ct);
}

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken ct);
}
