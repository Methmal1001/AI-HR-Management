using Microsoft.AspNetCore.Authorization;
using HRManagement.API.Configuration;
using HRManagement.API.Data;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.API.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class HealthController : ControllerBase
{
    private readonly HRDbContext _db;

    public HealthController(HRDbContext db) => _db = db;

    /// <summary>API and database connectivity check. Does not reveal connection details.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var dbOk = await _db.Database.CanConnectAsync(ct);
        var body = new { status = dbOk ? "Healthy" : "Degraded", database = dbOk ? "Connected" : "Unavailable", serverTime = SriLankaTime.Now };
        return dbOk ? Ok(body) : StatusCode(StatusCodes.Status503ServiceUnavailable, body);
    }
}
