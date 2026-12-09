namespace HRManagement.API.DTOs;

// ------------------------------------------------------------------ shared

/// <summary>Employee columns repeated on most HR lists.</summary>
public sealed record EmployeeRefDto(int Id, string Code, string Name, string Department);

public sealed record LookupDto(int Id, string Name);

// ------------------------------------------------------------------ organization

public sealed record DesignationDto(int Id, string Title, string? Grade, int DepartmentId, string Department, bool IsActive, int Headcount);

public sealed record ShiftDto(int Id, string Name, TimeOnly StartTime, TimeOnly EndTime, int BreakMinutes, int GraceMinutes, bool IsActive, int Headcount);

public sealed record HolidayDto(int Id, DateOnly HolidayDate, string Name, string HolidayType, string? Description);

public class DocumentQuery : PagedQuery
{
    public string? DocumentType { get; set; }
}

public sealed record EmployeeDocumentDto(int Id, EmployeeRefDto Employee, string DocumentType, string FileName, string? ContentType,
    long FileSizeBytes, DateTimeOffset CreatedAt);

// ------------------------------------------------------------------ attendance

public class AttendanceQuery : PagedQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? DepartmentId { get; set; }
    public string? Status { get; set; }
    public bool SuspiciousOnly { get; set; }
}

public sealed record AttendanceRecordDto(long Id, DateOnly AttendanceDate, EmployeeRefDto Employee, TimeOnly? InTime, TimeOnly? OutTime,
    int BreakMinutes, int? WorkMinutes, string StatusCode, string Status, string Shift, string Source, bool IsSuspicious, string? Remarks);

public sealed record StatusCountDto(string Code, string Name, int Count);

public sealed record AttendanceSummaryDto(DateOnly? From, DateOnly? To, DateOnly? FirstAvailable, DateOnly? LastAvailable,
    int TotalRecords, int SuspiciousRecords, IReadOnlyList<StatusCountDto> ByStatus);

// ------------------------------------------------------------------ leave

public class LeaveApplicationQuery : PagedQuery
{
    public string? Status { get; set; }
    public int? LeaveTypeId { get; set; }
    public int? DepartmentId { get; set; }
}

public sealed record LeaveApplicationDto(int Id, EmployeeRefDto Employee, string LeaveType, DateOnly StartDate, DateOnly EndDate,
    decimal TotalDays, string? Reason, string Status, string? ApprovedBy, DateTimeOffset AppliedAt, DateTimeOffset? DecidedAt);

public class LeaveBalanceQuery : PagedQuery
{
    public int? Year { get; set; }
    public int? LeaveTypeId { get; set; }
    public int? DepartmentId { get; set; }
}

public sealed record LeaveBalanceDto(int Id, EmployeeRefDto Employee, string LeaveType, int Year, decimal EntitledDays, decimal UsedDays, decimal RemainingDays);

public sealed record LeaveTypeDto(int Id, string Code, string Name, decimal AnnualEntitlementDays, bool IsPaid, bool RequiresDocument);

public sealed record LeaveSummaryDto(int Pending, int Approved, int Rejected, decimal ApprovedDaysThisYear, IReadOnlyList<LeaveTypeDto> LeaveTypes);

// ------------------------------------------------------------------ payroll

public class PayrollQuery : PagedQuery
{
    public int? Year { get; set; }
    public int? Month { get; set; }
    public int? DepartmentId { get; set; }
}

public sealed record PayrollDto(int Id, EmployeeRefDto Employee, int PayYear, int PayMonth, decimal BasicSalary, decimal Allowances,
    decimal OvertimePay, decimal GrossSalary, decimal EpfEmployee, decimal EpfEmployer, decimal Etf, decimal OtherDeductions, decimal NetSalary);

public sealed record PayrollPeriodDto(int Year, int Month);

public sealed record PayrollSummaryDto(int? Year, int? Month, int Employees, decimal TotalGross, decimal TotalNet, decimal TotalEpfEmployee,
    decimal TotalEpfEmployer, decimal TotalEtf, decimal TotalOvertime, IReadOnlyList<PayrollPeriodDto> Periods);

// ------------------------------------------------------------------ policies

public sealed record PolicyListItemDto(int Id, string PolicyCode, string Title, int CategoryId, string Category, DateOnly EffectiveDate,
    string CurrentVersion, string ApprovalStatus, bool IsSample);

public sealed record PolicyVersionDto(int Id, string VersionNumber, DateOnly EffectiveDate, string ApprovalStatus, string? ChangeSummary, DateTimeOffset CreatedAt);

public sealed record PolicyDetailDto(int Id, string PolicyCode, string Title, string Category, string Content, DateOnly EffectiveDate,
    string CurrentVersion, string ApprovalStatus, string? SourceDocument, bool IsSample, IReadOnlyList<PolicyVersionDto> Versions);

// ------------------------------------------------------------------ performance & training

public class ReviewQuery : PagedQuery
{
    public int? DepartmentId { get; set; }
    public string? Status { get; set; }
}

public sealed record PerformanceReviewDto(int Id, EmployeeRefDto Employee, string? Reviewer, DateOnly ReviewPeriodStart, DateOnly ReviewPeriodEnd,
    decimal Rating, string? Comments, string Status);

public class TrainingQuery : PagedQuery
{
    public string? Status { get; set; }
    public int? DepartmentId { get; set; }
}

public sealed record TrainingRecordDto(int Id, EmployeeRefDto Employee, string TrainingTitle, string? Provider, DateOnly StartDate, DateOnly EndDate,
    string Status, decimal? Score, bool CertificateIssued);

// ------------------------------------------------------------------ disciplinary

public class DisciplinaryQuery : PagedQuery
{
    public string? Status { get; set; }
    public string? Category { get; set; }
}

public sealed record DisciplinaryRecordDto(int Id, string CaseNumber, EmployeeRefDto Employee, DateOnly IncidentDate, string Category,
    string Description, string ActionTaken, string Status, string? IssuedBy, DateOnly? ClosedDate);

// ------------------------------------------------------------------ administration

public class UserQuery : PagedQuery
{
    public int? RoleId { get; set; }
    public bool? IsActive { get; set; }
}

/// <summary>User account without any credential data.</summary>
public sealed record UserDto(int Id, string Username, string Email, string? EmployeeCode, string? EmployeeName, IReadOnlyList<string> Roles,
    bool IsActive, int FailedLoginCount, DateTimeOffset? LockoutEnd, DateTimeOffset? LastLoginAt, DateTimeOffset CreatedAt);

public sealed record RoleDto(int Id, string Name, string? Description, int UserCount, IReadOnlyList<string> Members);

public class AuditLogQuery : PagedQuery
{
    public string? Action { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public sealed record AuditLogDto(long Id, DateTimeOffset Timestamp, string? Username, string Action, string? EntityName, string? EntityId,
    string? Details, string? IpAddress);

public sealed record SystemSettingDto(int Id, string Category, string Key, string Value, string? Description, DateTimeOffset UpdatedAt);

// ------------------------------------------------------------------ reports

public sealed record DepartmentAttendanceRowDto(string Department, int Employees, int Present, int Late, int Absent, int OnLeave, int HalfDay,
    int MissingPunch, int Suspicious, decimal PunctualityPercent);

public sealed record MonthlyAttendanceReportDto(int Year, int Month, int WorkingDays, IReadOnlyList<DepartmentAttendanceRowDto> Rows);

public sealed record LateArrivalRowDto(EmployeeRefDto Employee, int LateDays, int WorkedDays, decimal LatePercent, int AverageMinutesLate);

public sealed record LeaveUsageRowDto(string Department, string LeaveType, int Applications, decimal Days);

public sealed record HeadcountRowDto(string Department, string EmploymentType, string WorkLocation, int Employees);

public sealed record ReportPeriodsDto(IReadOnlyList<PayrollPeriodDto> AttendanceMonths, DateOnly? FirstDate, DateOnly? LastDate);
