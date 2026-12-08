namespace HRManagement.API.Entities;

public class PerformanceReview : AuditableEntity
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int? ReviewerId { get; set; }
    public DateOnly ReviewPeriodStart { get; set; }
    public DateOnly ReviewPeriodEnd { get; set; }

    /// <summary>1.0 – 5.0</summary>
    public decimal Rating { get; set; }
    public string? Comments { get; set; }

    /// <summary>Draft, Submitted, Acknowledged.</summary>
    public string Status { get; set; } = "Draft";

    public Employee Employee { get; set; } = null!;
    public Employee? Reviewer { get; set; }
}

public class TrainingRecord : AuditableEntity
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string TrainingTitle { get; set; } = string.Empty;
    public string? Provider { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>Scheduled, InProgress, Completed, Cancelled.</summary>
    public string Status { get; set; } = "Scheduled";
    public decimal? Score { get; set; }
    public bool CertificateIssued { get; set; }

    public Employee Employee { get; set; } = null!;
}
