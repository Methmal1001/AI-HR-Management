using System.Security.Claims;
using HRManagement.API.Configuration;
using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController : ControllerBase
{
    private readonly HRDbContext _db;
    private readonly ILogger<AuthController> _logger;

    public AuthController(HRDbContext db, ILogger<AuthController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var username = request.Username.Trim();
        var user = await _db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Username == username, ct);

        if (user is null || !user.IsActive)
            return Unauthorized(new ProblemDetails { Title = "Invalid username or password.", Status = 401 });

        if (user.LockoutEnd is { } lockedUntil && lockedUntil > SriLankaTime.Now)
            return StatusCode(423, new ProblemDetails { Title = "The account is temporarily locked.", Status = 423 });

        var verification = new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification is PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= 5)
            {
                user.LockoutEnd = SriLankaTime.Now.AddMinutes(30);
                user.FailedLoginCount = 0;
            }
            await _db.SaveChangesAsync(ct);
            await AuditAsync(user.Id, "LOGIN_FAILED", "User", user.Id.ToString(), "Invalid credentials", ct);
            return Unauthorized(new ProblemDetails { Title = "Invalid username or password.", Status = 401 });
        }

        user.FailedLoginCount = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = SriLankaTime.Now;
        await _db.SaveChangesAsync(ct);

        var roles = user.UserRoles.Select(ur => ur.Role.Name).Distinct().OrderBy(r => r).ToList();
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Email, user.Email),
            new("employee_id", user.EmployeeId?.ToString() ?? string.Empty),
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = true, AllowRefresh = true, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8) });

        await AuditAsync(user.Id, "LOGIN_SUCCESS", "User", user.Id.ToString(), null, ct);
        return Ok(new LoginResponse(user.Id, user.Username, user.Email, user.EmployeeId, roles));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null || !user.IsActive) return Unauthorized();
        var roles = user.UserRoles.Select(ur => ur.Role.Name).Distinct().OrderBy(r => r).ToList();
        return Ok(new AuthMeResponse(user.Id, user.Username, user.Email, user.EmployeeId, roles));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (int.TryParse(idValue, out var id))
            await AuditAsync(id, "LOGOUT", "User", id.ToString(), null, ct);
        return NoContent();
    }

    private async Task AuditAsync(int userId, string action, string entityName, string entityId, string? details, CancellationToken ct)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Details = details,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = SriLankaTime.Now,
        });
        await _db.SaveChangesAsync(ct);
    }
}
