namespace HRManagement.API.Entities;

public class AttendanceStatus
{
    public int Id { get; set; }

    /// <summary>PRESENT, LATE, ABSENT, LEAVE, HALF_DAY, HOLIDAY, WEEKEND, MISSING_IN, MISSING_OUT.</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

/// <summary>
/// One attendance punch record. No unique index on (EmployeeId, AttendanceDate) on purpose:
/// duplicate punches arrive from devices in practice and must be detectable by reports.
/// </summary>
public class AttendanceRecord : AuditableEntity
{
    public long Id { get; set; }
    public int EmployeeId { get; set; }
    public DateOnly AttendanceDate { get; set; }

    /// <summary>Actual clock-in time (Asia/Colombo). Not the same as CreatedAt.</summary>
    public TimeOnly? InTime { get; set; }

    /// <summary>Actual clock-out time (Asia/Colombo).</summary>
    public TimeOnly? OutTime { get; set; }

    public int BreakMinutes { get; set; }
    public int? WorkMinutes { get; set; }
    public int AttendanceStatusId { get; set; }
    public int ShiftId { get; set; }

    /// <summary>Biometric, MobileApp, Manual, Import.</summary>
    public string Source { get; set; } = string.Empty;

    public bool IsSuspicious { get; set; }
    public string? Remarks { get; set; }

    public Employee Employee { get; set; } = null!;
    public AttendanceStatus AttendanceStatus { get; set; } = null!;
    public Shift Shift { get; set; } = null!;
}
