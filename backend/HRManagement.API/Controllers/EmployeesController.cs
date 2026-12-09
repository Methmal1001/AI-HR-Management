using HRManagement.API.Authorization;
using Microsoft.AspNetCore.Authorization;
using HRManagement.API.DTOs;
using HRManagement.API.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.API.Controllers;

/// <summary>
/// Read-only employee endpoints. NOTE: JWT authentication and role/resource authorization are added
/// in the authentication phase; until then this API must only run on the local development machine.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.HrStaff)]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class EmployeesController : ControllerBase
{
    private readonly IEmployeeService _employees;

    public EmployeesController(IEmployeeService employees) => _employees = employees;

    /// <summary>Lists employees with search, department filter, sorting and pagination.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<EmployeeListItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] EmployeeQuery query, CancellationToken ct) =>
        Ok(await _employees.GetEmployeesAsync(query, ct));

    /// <summary>Gets one employee by database id.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<EmployeeDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var employee = await _employees.GetEmployeeAsync(id, ct);
        return employee is null ? NotFound() : Ok(employee);
    }
}
