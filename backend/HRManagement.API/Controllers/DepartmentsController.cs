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
public sealed class DepartmentsController : ControllerBase
{
    private readonly IEmployeeService _employees;

    public DepartmentsController(IEmployeeService employees) => _employees = employees;

    /// <summary>Lists departments with headcount.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DepartmentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await _employees.GetDepartmentsAsync(ct));
}
