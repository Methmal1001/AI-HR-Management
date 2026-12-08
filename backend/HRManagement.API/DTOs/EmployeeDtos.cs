namespace HRManagement.API.DTOs;

public class EmployeeQuery : PagedQuery
{
    public int? DepartmentId { get; set; }
}

public sealed record EmployeeListItemDto(
    int Id,
    string EmployeeCode,
    string FullName,
    string Email,
    string Department,
    string Designation,
    string EmploymentType,
    string EmploymentStatus,
    string WorkLocation);

public sealed record EmployeeDetailDto(
    int Id,
    string EmployeeCode,
    string FirstName,
    string LastName,
    string Email,
    string PhoneNumber,
    string Address,
    DateOnly DateOfBirth,
    DateOnly DateOfJoining,
    int DepartmentId,
    string Department,
    int DesignationId,
    string Designation,
    string EmploymentType,
    string EmploymentStatus,
    int? ReportingManagerId,
    string? ReportingManager,
    string WorkLocation,
    int ShiftId,
    string Shift,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record DepartmentDto(int Id, string Code, string Name, string? Description, int Headcount);
