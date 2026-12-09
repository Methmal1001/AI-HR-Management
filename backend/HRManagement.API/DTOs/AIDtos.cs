using System.ComponentModel.DataAnnotations;

namespace HRManagement.API.DTOs;

public sealed class AIChatRequest
{
    [Required, StringLength(2000, MinimumLength = 1)]
    public string Message { get; set; } = string.Empty;

    [StringLength(100)]
    public string? ConversationId { get; set; }
}

/// <summary>Outcome of one HR tool. <see cref="Data"/> is the raw result (not sent to the browser by the chat endpoints).</summary>
public sealed record AIToolResult(string ToolName, bool Success, object? Data, string? Error);
public sealed record AIReportReference(string ReportId, string FileName, string DownloadUrl);

/// <summary>Display-ready table: values already formatted (dates, times, numbers).</summary>
public sealed record AITable(string Title, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows, string? Note);

/// <summary>
/// A change the assistant prepared but did not make. It is saved only when the user confirms it
/// (POST /api/ai/actions/{id}/confirm). Status: Pending, Confirmed, Cancelled, Expired, Failed.
/// </summary>
public sealed record AIActionDto(
    string Id,
    string Title,
    IReadOnlyList<AIActionField> Fields,
    string Status,
    DateTimeOffset ExpiresAt);

public sealed record AIActionField(string Label, string Value);

public sealed record AIChatResponse(
    string Answer,
    IReadOnlyList<AIToolResult> ToolResults,
    IReadOnlyList<AIReportReference> Reports,
    string CorrelationId,
    bool UsedTools,
    AITable? Table = null,
    long ElapsedMs = 0,
    string? ConversationId = null,
    AIActionDto? Action = null);

// ------------------------------------------------------------------ chat history

public sealed record AIConversationSummaryDto(Guid Id, string Title, DateTimeOffset UpdatedAt, int MessageCount);

/// <summary>What is stored in AIMessages.Metadata (JSON) so a reopened conversation looks the same.</summary>
public sealed record AIMessageMetadata(
    AITable? Table = null,
    AIActionDto? Action = null,
    IReadOnlyList<AIToolResult>? ToolResults = null,
    long ElapsedMs = 0,
    bool Stopped = false);

public sealed record AIMessageDto(
    long Id,
    string Role,
    string Content,
    DateTimeOffset Timestamp,
    AITable? Table,
    AIActionDto? Action,
    IReadOnlyList<AIToolResult> ToolResults,
    long ElapsedMs,
    bool Stopped);

public sealed record AIHealthResponse(bool OllamaReachable, bool ModelAvailable, string Status, string Model);
public sealed record AICapabilitiesResponse(IReadOnlyList<string> Roles, IReadOnlyList<string> Capabilities);
