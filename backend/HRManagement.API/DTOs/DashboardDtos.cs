namespace HRManagement.API.DTOs;

public sealed record DashboardSummaryDto(
    int TotalEmployees,
    int TotalDepartments,
    int PendingLeaveApplications,
    DateOnly? AttendanceDate,
    AttendanceDaySummaryDto? Attendance,
    IReadOnlyList<DepartmentHeadcountDto> DepartmentHeadcount);

public sealed record AttendanceDaySummaryDto(
    int Present,
    int Late,
    int Absent,
    int OnLeave,
    int HalfDay,
    int MissingPunch,
    int ArrivedBeforeCutoff,
    TimeOnly Cutoff);

public sealed record DepartmentHeadcountDto(string Department, int Headcount);
