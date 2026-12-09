namespace HRManagement.API.Entities;

public class AIConversation : AuditableEntity
{
    public Guid Id { get; set; }
    public int UserId { get; set; }
    public bool IsActive { get; set; } = true;
    public User User { get; set; } = null!;
    public ICollection<AIMessage> Messages { get; set; } = new List<AIMessage>();
}

public class AIMessage
{
    public long Id { get; set; }
    public Guid ConversationId { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }

    /// <summary>JSON for the chat page: table, confirmation card, tool labels, response time. Null for plain text.</summary>
    public string? Metadata { get; set; }
    public AIConversation Conversation { get; set; } = null!;
}
