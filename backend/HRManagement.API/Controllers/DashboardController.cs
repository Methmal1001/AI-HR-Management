using HRManagement.API.Authorization;
using Microsoft.AspNetCore.Authorization;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.API.Controllers;

[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboard;

    public DashboardController(IDashboardService dashboard) => _dashboard = dashboard;

    /// <summary>Headline HR figures and the latest day's attendance summary.</summary>
    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(CancellationToken ct) => Ok(await _dashboard.GetSummaryAsync(ct));
}
