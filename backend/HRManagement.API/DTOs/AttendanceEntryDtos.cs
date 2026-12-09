using System.ComponentModel.DataAnnotations;

namespace HRManagement.API.DTOs;

/// <summary>Manual attendance entry by HR (POST /api/attendance and the AI Assistant's confirmed action).</summary>
public sealed class CreateAttendanceRequest
{
    /// <summary>Employee code (EMP0012) or a name that matches exactly one employee.</summary>
    [Required, StringLength(100, MinimumLength = 2)]
    public string Employee { get; set; } = string.Empty;

    [Required]
    public DateOnly AttendanceDate { get; set; }

    /// <summary>Actual clock-in time (Asia/Colombo). At least one of InTime / OutTime is required.</summary>
    public TimeOnly? InTime { get; set; }

    public TimeOnly? OutTime { get; set; }

    [StringLength(300)]
    public string? Remarks { get; set; }
}

/// <summary>
/// What would be saved, worked out exactly as the save does it. <see cref="Errors"/> non-empty = cannot be saved.
/// </summary>
public sealed record AttendancePreviewDto(
    EmployeeRefDto? Employee,
    DateOnly AttendanceDate,
    TimeOnly? InTime,
    TimeOnly? OutTime,
    int BreakMinutes,
    int? WorkMinutes,
    string? StatusCode,
    string? Status,
    string? Shift,
    string? Remarks,
    IReadOnlyList<string> Errors);
