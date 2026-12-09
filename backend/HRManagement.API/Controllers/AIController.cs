using System.Security.Claims;
using System.Text.Json;
using HRManagement.API.DTOs;
using HRManagement.API.Data;
using Microsoft.EntityFrameworkCore;
using HRManagement.API.Services.AI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.API.Controllers;

[ApiController]
[Authorize]
[Route("api/ai")]
[Produces("application/json")]
public sealed class AIController : ControllerBase
{
    private readonly IAIAgentService _agent;
    private readonly IOllamaService _ollama;
    private readonly IAIReportStore _reportStore;
    private readonly HRDbContext _db;

    public AIController(IAIAgentService agent, IOllamaService ollama, IAIReportStore reportStore, HRDbContext db)
    {
        _agent = agent;
        _ollama = ollama;
        _reportStore = reportStore;
        _db = db;
    }

    [HttpPost("chat")]
    public async Task<ActionResult<AIChatResponse>> Chat([FromBody] AIChatRequest request, CancellationToken ct)
    {
        var message = request.Message.Trim();
        if (message.Length is 0) return BadRequest(new ProblemDetails { Title = "A message is required.", Status = 400 });
        return Ok(await _agent.ChatAsync(message, User, request.ConversationId, null, ct));
    }

    /// <summary>
    /// Same as <c>POST /api/ai/chat</c>, but streams newline-delimited JSON so the page can show progress:
    /// <c>{"type":"status","text":"..."}</c> lines, <c>{"type":"delta","text":"..."}</c> lines with the answer as the
    /// model writes it, then one <c>{"type":"result","data":{...}}</c> line.
    /// </summary>
    [HttpPost("chat/stream")]
    [Produces("application/x-ndjson")]
    public async Task ChatStream([FromBody] AIChatRequest request, CancellationToken ct)
    {
        Response.ContentType = "application/x-ndjson; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";

        async Task Send(object payload)
        {
            await Response.WriteAsync(JsonSerializer.Serialize(payload, StreamJson) + "\n", ct);
            await Response.Body.FlushAsync(ct);
        }

        var message = request.Message.Trim();
        if (message.Length is 0)
        {
            await Send(new { type = "error", text = "A message is required." });
            return;
        }

        try
        {
            var result = await _agent.ChatAsync(message, User, request.ConversationId,
                text => Send(new { type = "status", text }), ct,
                text => text == AIAnswerWriter.ResetDraft
                    ? Send(new { type = "reset" })
                    : Send(new { type = "delta", text }));
            await Send(new { type = "result", data = result });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Stop button: the browser closed the request; the Ollama call was cancelled with it.
        }
    }

    private static readonly JsonSerializerOptions StreamJson = new(JsonSerializerDefaults.Web);

    // ---------------------------------------------------------------- confirmations

    /// <summary>Carries out a change the assistant prepared (for example an attendance record). Only the user who asked, within 15 minutes.</summary>
    [HttpPost("actions/{actionId}/confirm")]
    public async Task<ActionResult<AIChatResponse>> ConfirmAction(string actionId, CancellationToken ct) =>
        Ok(await _agent.ConfirmActionAsync(actionId, User, ct));

    [HttpPost("actions/{actionId}/cancel")]
    public async Task<ActionResult<AIChatResponse>> CancelAction(string actionId, CancellationToken ct) =>
        Ok(await _agent.CancelActionAsync(actionId, User, ct));

    // ---------------------------------------------------------------- history

    /// <summary>The user's conversations, newest first (up to 50).</summary>
    [HttpGet("conversations")]
    public async Task<ActionResult<IReadOnlyList<AIConversationSummaryDto>>> Conversations(CancellationToken ct) =>
        Ok(await _agent.GetConversationsAsync(User, ct));

    [HttpGet("conversations/{id:guid}/messages")]
    public async Task<ActionResult<IReadOnlyList<AIMessageDto>>> Messages(Guid id, CancellationToken ct) =>
        await _agent.GetMessagesAsync(id, User, ct) is { } messages ? Ok(messages) : NotFound();

    /// <summary>Removes a conversation from the user's history.</summary>
    [HttpDelete("conversations/{id:guid}")]
    public async Task<IActionResult> DeleteConversation(Guid id, CancellationToken ct) =>
        await _agent.DeleteConversationAsync(id, User, ct) ? NoContent() : NotFound();

    [HttpGet("health")]
    public async Task<ActionResult<AIHealthResponse>> Health([FromServices] Microsoft.Extensions.Options.IOptions<Configuration.OllamaOptions> options, CancellationToken ct)
    {
        var reachable = await _ollama.IsAvailableAsync(ct);
        var modelAvailable = reachable && await _ollama.IsModelAvailableAsync(ct);
        var status = !reachable ? "OllamaUnavailable" : modelAvailable ? "Ready" : "ModelUnavailable";
        return Ok(new AIHealthResponse(reachable, modelAvailable, status, options.Value.Model));
    }

    [HttpGet("capabilities")]
    public ActionResult<AICapabilitiesResponse> Capabilities()
    {
        var roles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).Distinct().ToList();
        var capabilities = new List<string>
        {
            "Search approved HR policies",
            "View my leave balance",
            "View my authorized leave applications"
        };
        if (roles.Any(r => r is "System Administrator" or "HR Portal Operating Officer" or "HR Manager" or "HR Officer"))
        {
            capabilities.AddRange(new[]
            {
                "Attendance summaries",
                "Early arrival records",
                "Late arrival records",
                "Missing attendance records",
                "Department attendance summaries",
                "Secure Excel attendance reports"
            });
        }
        if (roles.Contains("System Administrator"))
            capabilities.Add("AI service health details");
        return Ok(new AICapabilitiesResponse(roles, capabilities));
    }

    [HttpPost("chat/clear")]
    public async Task<IActionResult> Clear(CancellationToken ct)
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(idValue, out var userId))
        {
            var conversations = await _db.AIConversations
                .Where(c => c.UserId == userId && c.IsActive).ToListAsync(ct);
            foreach (var conversation in conversations)
                conversation.IsActive = false;
            await _db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    [HttpGet("reports/{reportId}")]
    public IActionResult Download(string reportId)
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idValue, out var userId)) return Unauthorized();
        var report = _reportStore.Get(reportId, userId);
        if (report is null) return NotFound();
        return File(report.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", report.FileName);
    }
}
