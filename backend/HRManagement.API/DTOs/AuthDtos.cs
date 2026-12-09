using System.ComponentModel.DataAnnotations;

namespace HRManagement.API.DTOs;

public sealed class LoginRequest
{
    [Required, StringLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string Password { get; set; } = string.Empty;
}

public sealed record LoginResponse(int UserId, string Username, string Email, int? EmployeeId, IReadOnlyList<string> Roles);

public sealed record AuthMeResponse(int UserId, string Username, string Email, int? EmployeeId, IReadOnlyList<string> Roles);
