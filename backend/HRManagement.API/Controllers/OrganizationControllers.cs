using System.Security.Claims;
using HRManagement.API.Authorization;
using Microsoft.AspNetCore.Authorization;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.API.Controllers;

// Read-only endpoints. JWT authentication / role authorization arrive in the authentication phase;
// until then the API must only run on the local development machine.

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/designations")]
[Produces("application/json")]
public sealed class DesignationsController : ControllerBase
{
    private readonly IOrganizationService _org;
    public DesignationsController(IOrganizationService org) => _org = org;

    /// <summary>Designations with department, grade and headcount.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DesignationDto>>> Get([FromQuery] int? departmentId, CancellationToken ct) =>
        Ok(await _org.GetDesignationsAsync(departmentId, ct));
}

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/shifts")]
[Produces("application/json")]
public sealed class ShiftsController : ControllerBase
{
    private readonly IOrganizationService _org;
    public ShiftsController(IOrganizationService org) => _org = org;

    /// <summary>Work shifts with the number of employees assigned.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ShiftDto>>> Get(CancellationToken ct) => Ok(await _org.GetShiftsAsync(ct));
}

[ApiController]
[Route("api/holidays")]
[Produces("application/json")]
public sealed class HolidaysController : ControllerBase
{
    private readonly IOrganizationService _org;
    public HolidaysController(IOrganizationService org) => _org = org;

    /// <summary>Holidays, optionally for one year. Sample dates — verify against the official calendar.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<HolidayDto>>> Get([FromQuery] int? year, CancellationToken ct) =>
        Ok(await _org.GetHolidaysAsync(year, ct));
}

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/employee-documents")]
[Produces("application/json")]
public sealed class EmployeeDocumentsController : ControllerBase
{
    private readonly IOrganizationService _org;
    public EmployeeDocumentsController(IOrganizationService org) => _org = org;

    /// <summary>Employee document metadata (no file contents).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<EmployeeDocumentDto>>> Get([FromQuery] DocumentQuery query, CancellationToken ct) =>
        Ok(await _org.GetDocumentsAsync(query, ct));
}

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/attendance")]
[Produces("application/json")]
public sealed class AttendanceController : ControllerBase
{
    private readonly IAttendanceService _attendance;
    private readonly IAttendanceEntryService _entries;

    public AttendanceController(IAttendanceService attendance, IAttendanceEntryService entries)
    {
        _attendance = attendance;
        _entries = entries;
    }

    /// <summary>Checks a manual entry (employee, status, work minutes, duplicates) without saving it.</summary>
    [HttpPost("preview")]
    public async Task<ActionResult<AttendancePreviewDto>> Preview([FromBody] CreateAttendanceRequest request, CancellationToken ct) =>
        Ok(await _entries.PreviewAsync(request, ct));

    /// <summary>Adds a manual attendance record (HR staff). 400 with the reasons if it cannot be saved.</summary>
    [HttpPost]
    public async Task<ActionResult<AttendanceRecordDto>> Create([FromBody] CreateAttendanceRequest request, CancellationToken ct)
    {
        var userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : (int?)null;
        var (record, preview) = await _entries.CreateAsync(request, userId, "HR portal", ct);
        if (record is null)
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["entry"] = preview.Errors.ToArray() })
            {
                Title = string.Join(" ", preview.Errors),
            });
        return Created($"/api/attendance?search={record.Employee.Code}", record);
    }

    /// <summary>Attendance records. Without from/to: the last 7 days that have data.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AttendanceRecordDto>>> Get([FromQuery] AttendanceQuery query, CancellationToken ct) =>
        Ok(await _attendance.GetRecordsAsync(query, ct));

    /// <summary>Record counts per attendance status for the same filters.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<AttendanceSummaryDto>> Summary([FromQuery] AttendanceQuery query, CancellationToken ct) =>
        Ok(await _attendance.GetSummaryAsync(query, ct));
}

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/leave")]
[Produces("application/json")]
public sealed class LeaveController : ControllerBase
{
    private readonly ILeaveService _leave;
    public LeaveController(ILeaveService leave) => _leave = leave;

    /// <summary>Leave applications.</summary>
    [HttpGet("applications")]
    public async Task<ActionResult<PagedResult<LeaveApplicationDto>>> Applications([FromQuery] LeaveApplicationQuery query, CancellationToken ct) =>
        Ok(await _leave.GetApplicationsAsync(query, ct));

    /// <summary>Leave balances (default: current year).</summary>
    [HttpGet("balances")]
    public async Task<ActionResult<PagedResult<LeaveBalanceDto>>> Balances([FromQuery] LeaveBalanceQuery query, CancellationToken ct) =>
        Ok(await _leave.GetBalancesAsync(query, ct));

    /// <summary>Application counts by status and the leave types.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<LeaveSummaryDto>> Summary(CancellationToken ct) => Ok(await _leave.GetSummaryAsync(ct));
}
