namespace HRManagement.API.Entities;

/// <summary>
/// Base type for entities that track creation and modification time.
/// Timestamps are stored as datetimeoffset in Sri Lankan local time (Asia/Colombo, +05:30).
/// </summary>
public abstract class AuditableEntity
{
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
