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

public interface IOrganizationService
{
    Task<IReadOnlyList<DesignationDto>> GetDesignationsAsync(int? departmentId, CancellationToken ct);
    Task<IReadOnlyList<ShiftDto>> GetShiftsAsync(CancellationToken ct);
    Task<IReadOnlyList<HolidayDto>> GetHolidaysAsync(int? year, CancellationToken ct);
    Task<PagedResult<EmployeeDocumentDto>> GetDocumentsAsync(DocumentQuery query, CancellationToken ct);
}

public interface IAttendanceService
{
    Task<PagedResult<AttendanceRecordDto>> GetRecordsAsync(AttendanceQuery query, CancellationToken ct);
    Task<AttendanceSummaryDto> GetSummaryAsync(AttendanceQuery query, CancellationToken ct);
}

public interface ILeaveService
{
    Task<PagedResult<LeaveApplicationDto>> GetApplicationsAsync(LeaveApplicationQuery query, CancellationToken ct);
    Task<PagedResult<LeaveBalanceDto>> GetBalancesAsync(LeaveBalanceQuery query, CancellationToken ct);
    Task<LeaveSummaryDto> GetSummaryAsync(CancellationToken ct);
}

public interface IHrOperationsService
{
    Task<PagedResult<PayrollDto>> GetPayrollAsync(PayrollQuery query, CancellationToken ct);
    Task<PayrollSummaryDto> GetPayrollSummaryAsync(int? year, int? month, int? departmentId, CancellationToken ct);
    Task<IReadOnlyList<PolicyListItemDto>> GetPoliciesAsync(int? categoryId, string? search, CancellationToken ct);
    Task<PolicyDetailDto?> GetPolicyAsync(int id, CancellationToken ct);
    Task<PagedResult<PerformanceReviewDto>> GetReviewsAsync(ReviewQuery query, CancellationToken ct);
    Task<PagedResult<TrainingRecordDto>> GetTrainingAsync(TrainingQuery query, CancellationToken ct);
    Task<PagedResult<DisciplinaryRecordDto>> GetDisciplinaryAsync(DisciplinaryQuery query, CancellationToken ct);
}

public interface IAdminService
{
    Task<PagedResult<UserDto>> GetUsersAsync(UserQuery query, CancellationToken ct);
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct);
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQuery query, CancellationToken ct);
    Task<IReadOnlyList<string>> GetAuditActionsAsync(CancellationToken ct);
    Task<IReadOnlyList<SystemSettingDto>> GetSettingsAsync(CancellationToken ct);
}

public interface IReportService
{
    Task<ReportPeriodsDto> GetPeriodsAsync(CancellationToken ct);
    Task<MonthlyAttendanceReportDto> GetMonthlyAttendanceAsync(int year, int month, CancellationToken ct);
    Task<IReadOnlyList<LateArrivalRowDto>> GetLateArrivalsAsync(DateOnly? from, DateOnly? to, int top, CancellationToken ct);
    Task<IReadOnlyList<LeaveUsageRowDto>> GetLeaveUsageAsync(int year, CancellationToken ct);
    Task<IReadOnlyList<HeadcountRowDto>> GetHeadcountAsync(CancellationToken ct);
}

public interface IAttendanceEntryService
{
    /// <summary>Validates a manual entry and works out status, work minutes and shift, without saving.</summary>
    Task<AttendancePreviewDto> PreviewAsync(CreateAttendanceRequest request, CancellationToken ct);

    /// <summary>Saves the entry if the preview has no errors, and writes an ATTENDANCE_MANUAL_ENTRY audit row.</summary>
    Task<(AttendanceRecordDto? Record, AttendancePreviewDto Preview)> CreateAsync(
        CreateAttendanceRequest request, int? userId, string channel, CancellationToken ct);
}
