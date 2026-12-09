using HRManagement.API.Authorization;
using Microsoft.AspNetCore.Authorization;
using System.ComponentModel.DataAnnotations;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.API.Controllers;

// Read-only endpoints. Payroll and audit data are sensitive: role authorization is added in the
// authentication phase; until then the API must only run on the local development machine.

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/payroll")]
[Produces("application/json")]
public sealed class PayrollController : ControllerBase
{
    private readonly IHrOperationsService _ops;
    public PayrollController(IHrOperationsService ops) => _ops = ops;

    /// <summary>Monthly payroll summaries per employee.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<PayrollDto>>> Get([FromQuery] PayrollQuery query, CancellationToken ct) =>
        Ok(await _ops.GetPayrollAsync(query, ct));

    /// <summary>Totals for a period plus the list of available periods.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<PayrollSummaryDto>> Summary([FromQuery, Range(2000, 2100)] int? year, [FromQuery, Range(1, 12)] int? month,
        [FromQuery] int? departmentId, CancellationToken ct) =>
        Ok(await _ops.GetPayrollSummaryAsync(year, month, departmentId, ct));
}

[ApiController]
[Route("api/policies")]
[Produces("application/json")]
public sealed class PoliciesController : ControllerBase
{
    private readonly IHrOperationsService _ops;
    public PoliciesController(IHrOperationsService ops) => _ops = ops;

    /// <summary>HR policies (sample policies are flagged with isSample).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PolicyListItemDto>>> Get([FromQuery] int? categoryId, [FromQuery, StringLength(100)] string? search,
        CancellationToken ct) =>
        Ok(await _ops.GetPoliciesAsync(categoryId, search, ct));

    /// <summary>One policy with its content and version history.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PolicyDetailDto>> GetById(int id, CancellationToken ct) =>
        await _ops.GetPolicyAsync(id, ct) is { } p ? Ok(p) : NotFound();
}

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/performance-reviews")]
[Produces("application/json")]
public sealed class PerformanceReviewsController : ControllerBase
{
    private readonly IHrOperationsService _ops;
    public PerformanceReviewsController(IHrOperationsService ops) => _ops = ops;

    [HttpGet]
    public async Task<ActionResult<PagedResult<PerformanceReviewDto>>> Get([FromQuery] ReviewQuery query, CancellationToken ct) =>
        Ok(await _ops.GetReviewsAsync(query, ct));
}

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/training")]
[Produces("application/json")]
public sealed class TrainingController : ControllerBase
{
    private readonly IHrOperationsService _ops;
    public TrainingController(IHrOperationsService ops) => _ops = ops;

    [HttpGet]
    public async Task<ActionResult<PagedResult<TrainingRecordDto>>> Get([FromQuery] TrainingQuery query, CancellationToken ct) =>
        Ok(await _ops.GetTrainingAsync(query, ct));
}

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/disciplinary")]
[Produces("application/json")]
public sealed class DisciplinaryController : ControllerBase
{
    private readonly IHrOperationsService _ops;
    public DisciplinaryController(IHrOperationsService ops) => _ops = ops;

    [HttpGet]
    public async Task<ActionResult<PagedResult<DisciplinaryRecordDto>>> Get([FromQuery] DisciplinaryQuery query, CancellationToken ct) =>
        Ok(await _ops.GetDisciplinaryAsync(query, ct));
}

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/reports")]
[Produces("application/json")]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _reports;
    public ReportsController(IReportService reports) => _reports = reports;

    /// <summary>Months and date range that have attendance data.</summary>
    [HttpGet("periods")]
    public async Task<ActionResult<ReportPeriodsDto>> Periods(CancellationToken ct) => Ok(await _reports.GetPeriodsAsync(ct));

    /// <summary>Attendance status counts per department for one month.</summary>
    [HttpGet("attendance-monthly")]
    public async Task<ActionResult<MonthlyAttendanceReportDto>> AttendanceMonthly([FromQuery, Range(2000, 2100)] int year,
        [FromQuery, Range(1, 12)] int month, CancellationToken ct) =>
        Ok(await _reports.GetMonthlyAttendanceAsync(year, month, ct));

    /// <summary>Employees ranked by late arrivals (default: the latest month with data).</summary>
    [HttpGet("late-arrivals")]
    public async Task<ActionResult<IReadOnlyList<LateArrivalRowDto>>> LateArrivals([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery, Range(1, 100)] int top = 15, CancellationToken ct = default) =>
        Ok(await _reports.GetLateArrivalsAsync(from, to, top, ct));

    /// <summary>Approved leave days by department and leave type.</summary>
    [HttpGet("leave-usage")]
    public async Task<ActionResult<IReadOnlyList<LeaveUsageRowDto>>> LeaveUsage([FromQuery, Range(2000, 2100)] int year, CancellationToken ct) =>
        Ok(await _reports.GetLeaveUsageAsync(year, ct));

    /// <summary>Active headcount by department, employment type and location.</summary>
    [HttpGet("headcount")]
    public async Task<ActionResult<IReadOnlyList<HeadcountRowDto>>> Headcount(CancellationToken ct) => Ok(await _reports.GetHeadcountAsync(ct));
}
