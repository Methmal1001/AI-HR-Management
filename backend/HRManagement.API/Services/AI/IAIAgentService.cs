using System.Security.Claims;
using HRManagement.API.DTOs;

namespace HRManagement.API.Services.AI;

public interface IAIAgentService
{
    /// <summary>Answers one question. <paramref name="progress"/> (optional) receives short status texts while it runs.</summary>
    Task<AIChatResponse> ChatAsync(string message, ClaimsPrincipal user, string? conversationId,
        Func<string, Task>? progress, CancellationToken ct, Func<string, Task>? answerDelta = null);

    /// <summary>Carries out a change the assistant prepared (only the user who asked can confirm it, within 15 minutes).</summary>
    Task<AIChatResponse> ConfirmActionAsync(string actionId, ClaimsPrincipal user, CancellationToken ct);

    Task<AIChatResponse> CancelActionAsync(string actionId, ClaimsPrincipal user, CancellationToken ct);

    Task<IReadOnlyList<AIConversationSummaryDto>> GetConversationsAsync(ClaimsPrincipal user, CancellationToken ct);

    /// <summary>Messages of one of the user's conversations; null if it is not theirs or was deleted.</summary>
    Task<IReadOnlyList<AIMessageDto>?> GetMessagesAsync(Guid conversationId, ClaimsPrincipal user, CancellationToken ct);

    Task<bool> DeleteConversationAsync(Guid conversationId, ClaimsPrincipal user, CancellationToken ct);
}
