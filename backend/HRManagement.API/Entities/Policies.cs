namespace HRManagement.API.Entities;

public class HRPolicyCategory : AuditableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    public ICollection<HRPolicy> Policies { get; set; } = new List<HRPolicy>();
}

public class HRPolicy : AuditableEntity
{
    public int Id { get; set; }

    /// <summary>Business identifier, e.g. POL-001.</summary>
    public string PolicyCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int CategoryId { get; set; }

    /// <summary>Content of the current version.</summary>
    public string Content { get; set; } = string.Empty;
    public DateOnly EffectiveDate { get; set; }
    public string CurrentVersion { get; set; } = "1.0";

    /// <summary>Draft, PendingApproval, Approved, Archived.</summary>
    public string ApprovalStatus { get; set; } = "Draft";
    public string? SourceDocument { get; set; }

    /// <summary>True for generated demonstration policies. These are NOT company-approved policies.</summary>
    public bool IsSample { get; set; }

    public HRPolicyCategory Category { get; set; } = null!;
    public ICollection<HRPolicyVersion> Versions { get; set; } = new List<HRPolicyVersion>();
}

public class HRPolicyVersion : AuditableEntity
{
    public int Id { get; set; }
    public int HRPolicyId { get; set; }
    public string VersionNumber { get; set; } = "1.0";
    public string Content { get; set; } = string.Empty;
    public DateOnly EffectiveDate { get; set; }
    public string ApprovalStatus { get; set; } = "Draft";
    public string? ChangeSummary { get; set; }

    public HRPolicy HRPolicy { get; set; } = null!;
}
