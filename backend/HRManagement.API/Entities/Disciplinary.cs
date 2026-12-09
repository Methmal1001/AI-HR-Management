namespace HRManagement.API.Entities;

public class DisciplinaryRecord : AuditableEntity
{
    public int Id { get; set; }

    /// <summary>Business identifier, e.g. DIS-2026-001.</summary>
    public string CaseNumber { get; set; } = string.Empty;
    public int EmployeeId { get; set; }
    public DateOnly IncidentDate { get; set; }

    /// <summary>Attendance, Conduct, Policy Breach, Performance, Safety.</summary>
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary>Counselling, Verbal Warning, Written Warning, Final Written Warning, Suspension, No Action.</summary>
    public string ActionTaken { get; set; } = string.Empty;

    /// <summary>Open, Under Review, Closed.</summary>
    public string Status { get; set; } = "Open";
    public int? IssuedById { get; set; }
    public DateOnly? ClosedDate { get; set; }

    public Employee Employee { get; set; } = null!;
    public Employee? IssuedBy { get; set; }
}

/// <summary>Key/value application settings maintained by administrators.</summary>
public class SystemSetting : AuditableEntity
{
    public int Id { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string? Description { get; set; }
}
