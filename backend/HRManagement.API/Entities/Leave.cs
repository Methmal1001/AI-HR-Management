namespace HRManagement.API.Entities;

public class LeaveType : AuditableEntity
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal AnnualEntitlementDays { get; set; }
    public bool IsPaid { get; set; } = true;
    public bool RequiresDocument { get; set; }
}

public class LeaveBalance : AuditableEntity
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int LeaveTypeId { get; set; }
    public int Year { get; set; }
    public decimal EntitledDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal RemainingDays => EntitledDays - UsedDays;

    public Employee Employee { get; set; } = null!;
    public LeaveType LeaveType { get; set; } = null!;
}

public class LeaveApplication : AuditableEntity
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int LeaveTypeId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalDays { get; set; }
    public string? Reason { get; set; }

    /// <summary>Pending, Approved, Rejected, Cancelled.</summary>
    public string Status { get; set; } = "Pending";

    public int? ApprovedById { get; set; }
    public DateTimeOffset AppliedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }

    public Employee Employee { get; set; } = null!;
    public LeaveType LeaveType { get; set; } = null!;
    public Employee? ApprovedBy { get; set; }
}

public class Holiday : AuditableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly HolidayDate { get; set; }

    /// <summary>Public, Bank, Mercantile, Poya.</summary>
    public string HolidayType { get; set; } = string.Empty;
    public string? Description { get; set; }
}
