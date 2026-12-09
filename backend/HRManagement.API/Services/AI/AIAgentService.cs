using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using HRManagement.API.Authorization;
using HRManagement.API.Configuration;
using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Entities;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HRManagement.API.Services.AI;

/// <summary>
/// AI HR Assistant, tuned for a CPU-only Ollama server:
///  1. one model call turns the question into a JSON command (constant, cached system prompt; ~20 output tokens);
///  2. the backend resolves the period to real dates and runs the approved, role-checked HR tool;
///  3. the backend writes the answer and a formatted table from the tool result (no second model call).
/// </summary>
public sealed class AIAgentService : IAIAgentService
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");

    private static readonly Dictionary<string, (string Tool, string Status)> ToolMap = new()
    {
        ["attendance_summary"] = ("GetAttendanceSummary", "Checking attendance totals..."),
        ["early_arrivals"] = ("GetEmployeesWithEarlyArrival", "Checking early arrivals..."),
        ["late_arrivals"] = ("GetLateArrivalEmployees", "Checking late arrivals..."),
        ["missing_attendance"] = ("GetMissingAttendanceRecords", "Checking missing attendance records..."),
        ["department_summary"] = ("GetDepartmentSummary", "Checking department attendance..."),
        ["attendance_report"] = ("GenerateAttendanceExcelReport", "Creating the Excel report..."),
        ["my_leave_balance"] = ("GetMyLeaveBalance", "Checking your leave balance..."),
        ["leave_applications"] = ("GetLeaveApplicationStatus", "Checking leave applications..."),
        ["policy_search"] = ("SearchHRPolicies", "Searching approved HR policies..."),
        ["employee_attendance"] = ("GetEmployeeAttendance", "Reading the employee's attendance records..."),
        ["holidays"] = ("GetHolidays", "Checking the holiday calendar..."),
        ["employee_directory"] = ("GetEmployeeDirectory", "Looking up employees..."),
        ["headcount"] = ("GetHeadcount", "Counting employees..."),
        ["on_leave"] = ("GetEmployeesOnLeave", "Checking who is on leave..."),
    };

    private readonly IOllamaService _ollama;
    private readonly IAIToolRegistry _toolRegistry;
    private readonly IAttendanceEntryService _attendanceEntries;
    private readonly AIPendingActionStore _pendingActions;
    private readonly HRDbContext _db;
    private readonly OllamaOptions _options;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<AIAgentService> _logger;

    public AIAgentService(
        IOllamaService ollama,
        IAIToolRegistry toolRegistry,
        IAttendanceEntryService attendanceEntries,
        AIPendingActionStore pendingActions,
        HRDbContext db,
        IOptions<OllamaOptions> options,
        IHttpContextAccessor httpContextAccessor,
        ILogger<AIAgentService> logger)
    {
        _ollama = ollama;
        _toolRegistry = toolRegistry;
        _attendanceEntries = attendanceEntries;
        _pendingActions = pendingActions;
        _db = db;
        _options = options.Value;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task<AIChatResponse> ChatAsync(string message, ClaimsPrincipal user, string? conversationId,
        Func<string, Task>? progress, CancellationToken ct, Func<string, Task>? answerDelta = null)
    {
        var clock = Stopwatch.StartNew();
        var partial = new StringBuilder(); // what the writer has written so far (kept if the user presses Stop)
        var correlationId = Guid.NewGuid().ToString("N");
        var userId = UserId(user);
        progress ??= _ => Task.CompletedTask;

        await AuditAsync(userId, "AI_REQUEST_RECEIVED", correlationId, null, ct);
        var conversation = await GetOrCreateConversationAsync(userId, conversationId, ct);
        var previousQuestion = await _db.AIMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversation.Id && m.Role == "user")
            .OrderByDescending(m => m.Timestamp).Select(m => m.Content).FirstOrDefaultAsync(ct);
        await SaveMessageAsync(conversation.Id, "user", message, null, ct);
        var firstName = await FirstNameAsync(user, ct);

        // Saves the assistant's reply (with its table / confirmation card, so history looks the same) and builds the response.
        async Task<AIChatResponse> Reply(string answer, string outcome, AIToolResult? tool = null, AITable? table = null,
            IReadOnlyList<AIReportReference>? reports = null, Func<long, AIActionDto>? action = null)
        {
            // Raw tool data stays on the server: the browser gets the formatted table.
            var tools = tool is null ? Array.Empty<AIToolResult>() : new[] { tool with { Data = null } };
            var messageId = await SaveMessageAsync(conversation.Id, "assistant", answer,
                new AIMessageMetadata(table, null, tools, clock.ElapsedMilliseconds), CancellationToken.None);
            var card = action?.Invoke(messageId);
            if (card is not null) await UpdateMetadataAsync(messageId, m => m with { Action = card }, CancellationToken.None);
            await AuditAsync(userId, outcome == "failed" ? "AI_REQUEST_FAILED" : "AI_REQUEST_COMPLETED", correlationId, outcome, CancellationToken.None);
            return new AIChatResponse(answer, tools, reports ?? Array.Empty<AIReportReference>(), correlationId,
                tool is not null, table, clock.ElapsedMilliseconds, conversation.Id.ToString(), card);
        }

        try
        {
            await progress("Understanding your question...");
            var completion = await _ollama.CompleteJsonAsync(
                AIQuestionRouter.SystemPrompt(SriLankaTime.Today),
                AIQuestionRouter.UserMessage(message, previousQuestion, firstName),
                AIQuestionRouter.Schema(),
                _options.RouterMaxTokens,
                ct);

            if (!completion.Success)
                return await Reply($"{completion.Error} Please try again shortly.", "failed");

            var decision = AIQuestionRouter.Parse(completion.Content);
            _logger.LogInformation("AI router chose {Decision} for request {CorrelationId}", completion.Content, correlationId);

            if (decision is { Tool: "chat", Reply: { } chatReply })
                return await Reply(chatReply, "chat"); // the model was told never to put HR facts in a chat reply

            if (decision is { Tool: "add_attendance" })
            {
                await progress("Checking the attendance details...");
                return await PrepareAttendanceAsync(decision, message, user, conversation.Id, Reply, ct);
            }

            // A company summary can't answer a question about one person: use that person's records instead.
            if (decision is { Tool: "attendance_summary" or "department_summary", Employee: not null })
                decision = decision with { Tool = "employee_attendance" };

            if (decision is null || !ToolMap.TryGetValue(decision.Tool, out var map))
                return await Reply(HelpText(user, firstName), "help");

            await progress(map.Status);
            var (arguments, range, note) = await BuildArgumentsAsync(decision, message, ct);
            var result = await _toolRegistry.ExecuteAsync(map.Tool, arguments, user, ct);

            var (answer, table, reports) = result.Success
                ? Compose(decision.Tool, result, range, note, decision)
                : (FriendlyError(result.Error, user), null, Array.Empty<AIReportReference>());

            // The agent's answer step: the writer model reads the rows and answers the actual question in its own
            // words. The template answer above is its checked summary, and the fallback if the writer is unavailable.
            var data = JsonSerializer.SerializeToElement(result.Data, Web);
            if (result.Success && ShouldWrite(decision.Tool) && AIAnswerWriter.HasRows(data) && !AsksForFullList(message))
            {
                await progress("Reading the records and writing the answer...");
                var facts = AIAnswerWriter.UserMessage(message,
                    AIQuestionRouter.IsFollowUp(message, previousQuestion) ? previousQuestion : null,
                    SriLankaTime.Today, LookupText(decision, map.Status), range is null ? null : RangeText(range),
                    note, answer, data, _options.FactsMaxChars);
                var written = await _ollama.StreamChatAsync(
                    _options.WriterModel, AIAnswerWriter.SystemPrompt, facts, _options.WriterMaxTokens,
                    async piece => { partial.Append(piece); await (answerDelta?.Invoke(piece) ?? Task.CompletedTask); },
                    ct);
                var problem = written is { Success: true, Content: { } text } && !string.IsNullOrWhiteSpace(text)
                    ? AIAnswerWriter.Check(text, facts, written.Timings?.OutputTokens >= _options.WriterMaxTokens)
                    : $"writer unavailable ({written.Error})";
                if (problem is null)
                    answer = AIAnswerWriter.Neutral(written.Content!.Trim());
                else
                {
                    // The checked template answer (and the full table) is shown instead of a doubtful written answer.
                    _logger.LogWarning("AI written answer not used: {Problem}", problem);
                    partial.Clear();
                    await (answerDelta?.Invoke(AIAnswerWriter.ResetDraft) ?? Task.CompletedTask);
                }
            }
            return await Reply(answer, decision.Tool, result, table, reports);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The user pressed Stop (the request was aborted). Keep the history readable, then let the cancellation end the request.
            var stoppedText = partial.Length > 0 ? $"{partial.ToString().Trim()} …\n\nYou stopped this response." : "You stopped this response.";
            await SaveMessageAsync(conversation.Id, "assistant", stoppedText,
                new AIMessageMetadata(Stopped: true, ElapsedMs: clock.ElapsedMilliseconds), CancellationToken.None);
            await AuditAsync(userId, "AI_REQUEST_STOPPED", correlationId, null, CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI agent processing failed");
            return await Reply("I could not complete the request safely. Please try again.", "failed");
        }
    }

    // ------------------------------------------------------------------ data changes (always confirmed by the user)

    private delegate Task<AIChatResponse> ReplyFunc(string answer, string outcome, AIToolResult? tool = null, AITable? table = null,
        IReadOnlyList<AIReportReference>? reports = null, Func<long, AIActionDto>? action = null);

    /// <summary>
    /// Works out the attendance record the user asked for and shows it as a confirmation card. Nothing is saved here:
    /// the record is created only by <see cref="ConfirmActionAsync"/>.
    /// </summary>
    private async Task<AIChatResponse> PrepareAttendanceAsync(RouterDecision d, string message, ClaimsPrincipal user, Guid conversationId,
        ReplyFunc reply, CancellationToken ct)
    {
        if (!IsStaff(user))
            return await reply("Sorry, only HR staff can add attendance records. I can still help you with your own leave and HR policies.", "add_attendance_denied");
        if (d.Employee is null)
            return await reply("Sure, I can add that. Which employee is it for? Please include the employee code (for example EMP0012), the date and the clock-in and clock-out times.", "add_attendance_incomplete");

        // The date is read from the user's own words first: the model often leaves the date field out.
        var today = SriLankaTime.Today;
        var date = DateInText(message, today) ?? d.From ?? d.Period switch
        {
            "yesterday" => today.AddDays(-1),
            _ => today,
        };
        var request = new CreateAttendanceRequest
        {
            Employee = d.Employee,
            AttendanceDate = date,
            InTime = d.InTime,
            OutTime = d.OutTime,
            Remarks = d.Note,
        };
        var preview = await _attendanceEntries.PreviewAsync(request, ct);
        if (preview.Errors.Count > 0)
            return await reply("I can't add this attendance record yet: " + string.Join(" ", preview.Errors), "add_attendance_invalid");

        var expires = SriLankaTime.Now.Add(AIPendingActionStore.Lifetime);
        var fields = new List<AIActionField>
        {
            new("Employee", $"{preview.Employee!.Name} ({preview.Employee.Code})"),
            new("Department", preview.Employee.Department ?? "—"),
            new("Date", Day(preview.AttendanceDate) + $" ({preview.AttendanceDate.DayOfWeek})"),
            new("Clock-in", preview.InTime?.ToString("HH:mm") ?? "— (missing)"),
            new("Clock-out", preview.OutTime?.ToString("HH:mm") ?? "— (missing)"),
            new("Status", preview.Status ?? "—"),
            new("Worked", preview.WorkMinutes is { } m ? $"{m / 60} h {m % 60:00} min (after {preview.BreakMinutes} min break)" : "—"),
            new("Shift", preview.Shift ?? "—"),
            new("Source", "Manual (AI Assistant)"),
        };
        if (preview.Remarks is not null) fields.Add(new("Note", preview.Remarks));

        var actionId = AIPendingActionStore.NewId();
        var text = $"Here's the attendance record I'll add for {preview.Employee.Name}. Please check it and click Confirm to save it, or Cancel.";
        return await reply(text, "add_attendance_prepared", action: messageId =>
        {
            var card = new AIActionDto(actionId, "Add attendance record", fields, "Pending", expires);
            _pendingActions.Add(new PendingAIAction(actionId, UserId(user), conversationId, messageId, "add_attendance", request, card, expires));
            return card;
        });
    }

    public async Task<AIChatResponse> ConfirmActionAsync(string actionId, ClaimsPrincipal user, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        var userId = UserId(user);
        var pending = _pendingActions.Take(actionId, userId);
        if (pending is null)
            return new AIChatResponse("This request has expired or was already handled, so nothing was saved. Please ask again.",
                [], [], actionId, false, null, clock.ElapsedMilliseconds);

        if (!IsStaff(user))
            return await FinishActionAsync(pending, "Failed", "Sorry, only HR staff can add attendance records.", null, clock, ct);

        var (record, preview) = await _attendanceEntries.CreateAsync(pending.Attendance, userId, "AI Assistant", ct);
        if (record is null)
            return await FinishActionAsync(pending, "Failed", "I couldn't save it: " + string.Join(" ", preview.Errors), null, clock, ct);

        var table = new AITable("Saved attendance record", ["Record", "Date", "Employee", "In", "Out", "Status"],
            [Row($"#{record.Id}", Day(record.AttendanceDate), $"{record.Employee.Name} ({record.Employee.Code})",
                record.InTime?.ToString("HH:mm") ?? "—", record.OutTime?.ToString("HH:mm") ?? "—", record.Status)], null);
        return await FinishActionAsync(pending, "Confirmed",
            $"Done! I've added the attendance record for {record.Employee.Name} on {Day(record.AttendanceDate)} ({record.Status}). It now appears on the Attendance page.",
            table, clock, ct);
    }

    public async Task<AIChatResponse> CancelActionAsync(string actionId, ClaimsPrincipal user, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        var pending = _pendingActions.Take(actionId, UserId(user));
        if (pending is null)
            return new AIChatResponse("This request was already handled or has expired.", [], [], actionId, false, null, clock.ElapsedMilliseconds);
        return await FinishActionAsync(pending, "Cancelled", "Okay, I've cancelled it. Nothing was saved.", null, clock, ct);
    }

    /// <summary>Marks the card in history with its outcome and adds the assistant's follow-up message.</summary>
    private async Task<AIChatResponse> FinishActionAsync(PendingAIAction pending, string status, string answer, AITable? table,
        Stopwatch clock, CancellationToken ct)
    {
        await UpdateMetadataAsync(pending.MessageId, m => m with { Action = (m.Action ?? pending.Card) with { Status = status } }, ct);
        await SaveMessageAsync(pending.ConversationId, "assistant", answer, new AIMessageMetadata(table, ElapsedMs: clock.ElapsedMilliseconds), ct);
        await AuditAsync(pending.UserId, $"AI_ACTION_{status.ToUpperInvariant()}", pending.Id, pending.Kind, ct);
        return new AIChatResponse(answer, [], [], pending.Id, false, table, clock.ElapsedMilliseconds,
            pending.ConversationId.ToString(), pending.Card with { Status = status });
    }

    // ------------------------------------------------------------------ chat history

    public async Task<IReadOnlyList<AIConversationSummaryDto>> GetConversationsAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var userId = UserId(user);
        var rows = await _db.AIConversations.AsNoTracking()
            .Where(c => c.UserId == userId && c.IsActive && c.Messages.Any())
            .OrderByDescending(c => c.UpdatedAt).Take(50)
            .Select(c => new
            {
                c.Id,
                c.UpdatedAt,
                Count = c.Messages.Count,
                First = c.Messages.Where(m => m.Role == "user").OrderBy(m => m.Timestamp).Select(m => m.Content).FirstOrDefault(),
            }).ToListAsync(ct);
        return rows.Select(r => new AIConversationSummaryDto(r.Id, Title(r.First), r.UpdatedAt, r.Count)).ToList();

        static string Title(string? first) =>
            string.IsNullOrWhiteSpace(first) ? "New conversation" : first.Length > 60 ? first[..57].TrimEnd() + "..." : first;
    }

    public async Task<IReadOnlyList<AIMessageDto>?> GetMessagesAsync(Guid conversationId, ClaimsPrincipal user, CancellationToken ct)
    {
        var userId = UserId(user);
        var owned = await _db.AIConversations.AnyAsync(c => c.Id == conversationId && c.UserId == userId && c.IsActive, ct);
        if (!owned) return null;

        var now = SriLankaTime.Now;
        var messages = await _db.AIMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.Timestamp).ThenBy(m => m.Id).Take(500).ToListAsync(ct);
        return messages.Select(m =>
        {
            var meta = ReadMetadata(m.Metadata);
            var action = meta.Action is { Status: "Pending" } a && a.ExpiresAt <= now ? a with { Status = "Expired" } : meta.Action;
            return new AIMessageDto(m.Id, m.Role, m.Content, m.Timestamp, meta.Table, action,
                meta.ToolResults ?? Array.Empty<AIToolResult>(), meta.ElapsedMs, meta.Stopped);
        }).ToList();
    }

    /// <summary>Removes the conversation from the user's history (kept in the database for the audit trail).</summary>
    public async Task<bool> DeleteConversationAsync(Guid conversationId, ClaimsPrincipal user, CancellationToken ct)
    {
        var userId = UserId(user);
        var conversation = await _db.AIConversations.FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId && c.IsActive, ct);
        if (conversation is null) return false;
        conversation.IsActive = false;
        conversation.UpdatedAt = SriLankaTime.Now;
        await _db.SaveChangesAsync(ct);
        await AuditAsync(userId, "AI_CONVERSATION_DELETED", conversationId.ToString(), null, ct);
        return true;
    }

    private static AIMessageMetadata ReadMetadata(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new AIMessageMetadata();
        try { return JsonSerializer.Deserialize<AIMessageMetadata>(json, Web) ?? new AIMessageMetadata(); }
        catch (JsonException) { return new AIMessageMetadata(); }
    }

    private async Task UpdateMetadataAsync(long messageId, Func<AIMessageMetadata, AIMessageMetadata> change, CancellationToken ct)
    {
        var message = await _db.AIMessages.FirstOrDefaultAsync(m => m.Id == messageId, ct);
        if (message is null) return;
        message.Metadata = JsonSerializer.Serialize(change(ReadMetadata(message.Metadata)), Web);
        await _db.SaveChangesAsync(ct);
    }

    private static int UserId(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    // ------------------------------------------------------------------ dates and tool arguments

    private sealed record DateRange(DateOnly Start, DateOnly End);

    private async Task<(JsonElement Arguments, DateRange? Range, string? Note)> BuildArgumentsAsync(
        RouterDecision d, string message, CancellationToken ct)
    {
        var args = new Dictionary<string, object?>();
        DateRange? range = null;
        string? note = null;

        switch (d.Tool)
        {
            case "my_leave_balance":
                args["year"] = d.Year ?? SriLankaTime.Today.Year;
                break;
            case "leave_applications":
                if (d.Status is not null) args["status"] = d.Status;
                break;
            case "policy_search":
                args["search"] = d.Search ?? (message.Length > 100 ? message[..100] : message);
                break;
            case "employee_directory":
                if ((d.Employee ?? d.Search) is { } who) args["search"] = who;
                if (d.Department is not null) args["department"] = d.Department;
                break;
            case "headcount":
                if (d.Department is not null) args["department"] = d.Department;
                break;
            case "holidays":
            case "on_leave":
                // Calendar questions mean the whole period ("this month" = all of December, not 1st–today), and may look ahead.
                (range, _) = await ResolveRangeAsync(d, d.Tool == "holidays" ? "upcoming" : "today", ct, wholePeriod: true);
                args["start_date"] = range.Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                args["end_date"] = range.End.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (d.Department is not null) args["department"] = d.Department;
                break;
            default:
                (range, note) = await ResolveRangeAsync(d, d.Tool is "department_summary" or "employee_attendance" ? "this_month" : "today", ct);
                args["start_date"] = range.Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                args["end_date"] = range.End.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (d.Department is not null) args["department"] = d.Department;
                if (d.Employee is not null) args["employee"] = d.Employee;
                break;
        }
        return (JsonSerializer.SerializeToElement(args), range, note);
    }

    /// <summary>Turns the model's period into dates. A single day without data falls back to the latest day with data.</summary>
    // wholePeriod: calendar questions (holidays, planned leave) - "this month" means the whole month, future periods
    // are allowed and there is no fallback to the latest attendance day.
    private async Task<(DateRange Range, string? Note)> ResolveRangeAsync(RouterDecision d, string defaultPeriod, CancellationToken ct,
        bool wholePeriod = false)
    {
        var today = SriLankaTime.Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        var period = d.Period ?? (d.From is not null ? "dates" : defaultPeriod);
        var upTo = (DateOnly last) => wholePeriod ? last : today;

        var (start, end) = period switch
        {
            "dates" when d.From is { } from => (from, d.To ?? from),
            "yesterday" => (today.AddDays(-1), today.AddDays(-1)),
            "this_week" => (monday, upTo(monday.AddDays(6))),
            "last_week" => (monday.AddDays(-7), monday.AddDays(-1)),
            "next_week" => (monday.AddDays(7), monday.AddDays(13)),
            "this_month" => (firstOfMonth, upTo(firstOfMonth.AddMonths(1).AddDays(-1))),
            "last_month" => (firstOfMonth.AddMonths(-1), firstOfMonth.AddDays(-1)),
            "next_month" => (firstOfMonth.AddMonths(1), firstOfMonth.AddMonths(2).AddDays(-1)),
            "last_30_days" => (today.AddDays(-29), today),
            "this_year" => (new DateOnly(today.Year, 1, 1), upTo(new DateOnly(today.Year, 12, 31))),
            "next_year" => (new DateOnly(today.Year + 1, 1, 1), new DateOnly(today.Year + 1, 12, 31)),
            "upcoming" => (today, today.AddDays(365)),
            _ => (today, today),
        };
        if (end < start) (start, end) = (end, start);
        if (end.DayNumber - start.DayNumber > 366) start = end.AddDays(-366);

        string? note = null;
        if (!wholePeriod && start == end && !await _db.AttendanceRecords.AnyAsync(a => a.AttendanceDate == start, ct))
        {
            var latest = await _db.AttendanceRecords.Where(a => a.AttendanceDate <= start)
                .MaxAsync(a => (DateOnly?)a.AttendanceDate, ct);
            if (latest is { } day)
            {
                note = $"There's no attendance data for {Day(start)} yet, so I used the latest day available, {Day(day)}.";
                start = end = day;
            }
        }
        return (new DateRange(start, end), note);
    }

    // ------------------------------------------------------------------ answers written by the backend

    private (string Answer, AITable? Table, IReadOnlyList<AIReportReference> Reports) Compose(
        string tool, AIToolResult result, DateRange? range, string? note, RouterDecision d)
    {
        var data = JsonSerializer.SerializeToElement(result.Data, Web);
        var when = range is null ? "" : RangeText(range);
        var at = range is not null && range.Start != range.End ? $"from {when}" : $"on {when}";
        var none = Array.Empty<AIReportReference>();
        string WithNote(string text) => note is null ? text : $"{note}\n{text}";
        string Limited(int count) => Bool(data, "limited") ? $" Showing the first {count} records; narrow the date range to see all." : "";

        switch (tool)
        {
            case "early_arrivals":
            {
                var rows = Items(data, "records");
                if (rows.Count == 0) return (WithNote($"Nobody clocked in before 9:00 AM on {when}."), null, none);
                var people = rows.Select(r => Str(r, "employeeCode")).Distinct().Count();
                var earliest = rows.OrderBy(r => Time(r, "inTime"), StringComparer.Ordinal).First();
                var text = (range is not null && range.Start == range.End
                        ? $"On {when}, {people} employee{Plural(people)} clocked in before 9:00 AM."
                        : $"From {when}, there were {rows.Count} check-in{Plural(rows.Count)} before 9:00 AM by {people} employee{Plural(people)}.")
                    + $" The earliest was {Str(earliest, "employeeName")} ({Str(earliest, "department")}) at {Time(earliest, "inTime")}."
                    + $" You can see everyone in the table below.{Limited(rows.Count)}";
                return (WithNote(text), new AITable($"Early arrivals · {when}",
                    ["Date", "Code", "Employee", "Department", "In time", "Shift"],
                    rows.Select(r => Row(Date(r, "attendanceDate"), Str(r, "employeeCode"), Str(r, "employeeName"),
                        Str(r, "department"), Time(r, "inTime"), Str(r, "shift"))).ToList(), null), none);
            }
            case "late_arrivals":
            {
                var rows = Items(data, "records");
                if (rows.Count == 0) return (WithNote($"Good news: nobody was late {at}."), null, none);
                var people = rows.Select(r => Str(r, "employeeCode")).Distinct().Count();
                var top = rows.GroupBy(r => Str(r, "employeeName")).OrderByDescending(g => g.Count()).First();
                var text = $"I found {rows.Count} late arrival{Plural(rows.Count)} {at}, by {people} employee{Plural(people)}."
                    + (top.Count() > 1 ? $" {top.Key} was late most often ({top.Count()} times)." : "")
                    + $" The details are in the table below.{Limited(rows.Count)}";
                return (WithNote(text), new AITable($"Late arrivals · {when}",
                    ["Date", "Code", "Employee", "Department", "In time", "Shift start", "Grace (min)"],
                    rows.Select(r => Row(Date(r, "attendanceDate"), Str(r, "employeeCode"), Str(r, "employeeName"),
                        Str(r, "department"), Time(r, "inTime"), Time(r, "shiftStartTime"), Num(r, "graceMinutes"))).ToList(), null), none);
            }
            case "missing_attendance":
            {
                var rows = Items(data, "records");
                if (rows.Count == 0) return (WithNote($"Everyone clocked in and out properly {at}. No missing records."), null, none);
                var text = $"{char.ToUpper(at[0])}{at[1..]}, {rows.Count} record{Plural(rows.Count)} {(rows.Count == 1 ? "is" : "are")} missing a clock-in or clock-out time."
                    + $" These employees may need to submit a manual attendance correction.{Limited(rows.Count)}";
                return (WithNote(text), new AITable($"Missing attendance · {when}",
                    ["Date", "Code", "Employee", "Department", "In", "Out", "Status"],
                    rows.Select(r => Row(Date(r, "attendanceDate"), Str(r, "employeeCode"), Str(r, "employeeName"),
                        Str(r, "department"), Time(r, "inTime"), Time(r, "outTime"), Str(r, "status"))).ToList(), null), none);
            }
            case "attendance_summary":
            {
                var total = Int(data, "totalRecords");
                if (total == 0) return (WithNote($"I couldn't find any attendance records for {when}."), null, none);
                var statuses = Items(data, "byStatus").Where(s => Int(s, "count") > 0).OrderByDescending(s => Int(s, "count")).ToList();
                string Share(JsonElement s) => $"{Int(s, "count")} {Str(s, "name").ToLowerInvariant()} ({Int(s, "count") * 100.0 / total:0}%)";
                var parts = statuses.Take(4).Select(Share).ToList();
                var list = parts.Count > 1 ? string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1] : parts.FirstOrDefault();
                var suspicious = Int(data, "suspiciousRecords");
                var text = $"Here's the attendance for {when}. Out of {total} records: {list}."
                    + (suspicious > 0 ? $" {suspicious} record{Plural(suspicious)} looked unusual and {(suspicious == 1 ? "was" : "were")} flagged for HR to check." : "");
                return (WithNote(text), new AITable($"Attendance by status · {when}", ["Status", "Records", "Share"],
                    statuses.Select(s => Row(Str(s, "name"), Int(s, "count").ToString(En),
                        (Int(s, "count") * 100.0 / total).ToString("0.0", En) + "%")).ToList(), null), none);
            }
            case "department_summary":
            {
                var rows = Items(data, "departments");
                var month = range is null ? "" : new DateTime(range.Start.Year, range.Start.Month, 1).ToString("MMMM yyyy", En);
                if (rows.Count == 0) return (WithNote($"No department attendance was found for {month}."), null, none);
                var best = rows.MaxBy(r => Dec(r, "punctualityPercent"));
                var worst = rows.MinBy(r => Dec(r, "punctualityPercent"));
                var text = rows.Count == 1
                    ? $"In {month}, {Str(rows[0], "department")} was on time {Dec(rows[0], "punctualityPercent"):0.#}% of the time, with {Int(rows[0], "late")} late and {Int(rows[0], "absent")} absent records."
                    : $"Here's how each department did in {month}. {Str(best!, "department")} was the most punctual ({Dec(best!, "punctualityPercent"):0.#}% on time), and {Str(worst!, "department")} had the most room to improve ({Dec(worst!, "punctualityPercent"):0.#}%).";
                return (WithNote(text), new AITable($"Department attendance · {month}",
                    ["Department", "Employees", "Present", "Late", "Absent", "On leave", "Punctuality"],
                    rows.Select(r => Row(Str(r, "department"), Num(r, "employees"), Num(r, "present"), Num(r, "late"),
                        Num(r, "absent"), Num(r, "onLeave"), Dec(r, "punctualityPercent").ToString("0.#", En) + "%")).ToList(), null), none);
            }
            case "attendance_report":
            {
                var count = Int(data, "recordCount");
                var reportId = Str(data, "reportId");
                var fileName = Str(data, "fileName");
                var text = count == 0
                    ? $"I created the Excel report for {when}, but there were no early arrivals to include."
                    : $"Your Excel report of early arrivals for {when} is ready. It has {count} record{Plural(count)}. Click the button below to download it.";
                return (WithNote(text), null, [new AIReportReference(reportId, fileName, $"/api/ai/reports/{reportId}")]);
            }
            case "my_leave_balance":
            {
                var rows = Items(data, "balances");
                var year = Int(data, "year");
                if (rows.Count == 0) return ($"I couldn't find any leave balance for you in {year}. Please check with HR.", null, none);
                var parts = rows.Select(r => $"{Dec(r, "remainingDays"):0.#} day{Plural((int)Dec(r, "remainingDays"))} of {Str(r, "name").ToLowerInvariant()}").ToList();
                var list = parts.Count > 1 ? string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1] : parts[0];
                return ($"You have {list} left for {year}.", new AITable($"Leave balance · {year}",
                    ["Leave type", "Entitled", "Used", "Remaining"],
                    rows.Select(r => Row(Str(r, "name"), Dec(r, "entitledDays").ToString("0.#", En),
                        Dec(r, "usedDays").ToString("0.#", En), Dec(r, "remainingDays").ToString("0.#", En))).ToList(), null), none);
            }
            case "leave_applications":
            {
                var rows = Items(data, "applications");
                var which = d.Status is null ? "" : d.Status.ToLowerInvariant() + " ";
                if (rows.Count == 0) return ($"There are no {which}leave applications right now.", null, none);
                var showEmployee = rows.Any(r => Str(r, "employeeName") != "—");
                var text = (showEmployee ? $"There {(rows.Count == 1 ? "is" : "are")} {rows.Count} {which}leave application{Plural(rows.Count)}" : $"You have {rows.Count} {which}leave application{Plural(rows.Count)}")
                    + (rows.Count >= 100 ? " (showing the most recent 100)." : ".") + " Here they are:";
                var columns = showEmployee
                    ? new[] { "Employee", "Leave type", "From", "To", "Days", "Status" }
                    : new[] { "Leave type", "From", "To", "Days", "Status" };
                return (text, new AITable("Leave applications", columns, rows.Select(r =>
                {
                    var cells = new List<string>();
                    if (showEmployee) cells.Add($"{Str(r, "employeeName")} ({Str(r, "employeeCode")})");
                    cells.AddRange([Str(r, "leaveType"), Date(r, "startDate"), Date(r, "endDate"), Dec(r, "totalDays").ToString("0.#", En), Str(r, "status")]);
                    return (IReadOnlyList<string>)cells;
                }).ToList(), null), none);
            }
            case "policy_search":
                return ComposePolicy(data, d.Search);
            case "employee_attendance":
            {
                var candidates = Items(data, "candidates");
                if (!data.TryGetProperty("employee", out var person) || person.ValueKind != JsonValueKind.Object)
                {
                    if (candidates.Count == 0)
                        return ($"I couldn't find an employee called \"{d.Employee}\". Try their employee code (for example EMP0012) or check the spelling.", null, none);
                    return ($"I found {candidates.Count} employees matching \"{d.Employee}\". Which one do you mean? You can reply with the employee code.",
                        new AITable("Matching employees", ["Code", "Employee", "Department", "Job title"],
                            candidates.Select(c => Row(Str(c, "employeeCode"), Str(c, "employeeName"), Str(c, "department"), Str(c, "designation"))).ToList(), null), none);
                }
                var name = $"{Str(person, "employeeName")} ({Str(person, "employeeCode")}, {Str(person, "department")})";
                var rows = Items(data, "records");
                var leave = Items(data, "leave");
                if (rows.Count == 0)
                    return (WithNote($"{name} has no attendance records {at}." + (leave.Count > 0 ? $" They had {leave.Count} approved leave period{Plural(leave.Count)} in that time." : "")), null, none);
                var statuses = Items(data, "byStatus").Select(s => $"{Int(s, "count")} {Str(s, "status").ToLowerInvariant()}").ToList();
                var list = statuses.Count > 1 ? string.Join(", ", statuses.Take(statuses.Count - 1)) + " and " + statuses[^1] : statuses[0];
                var total = Int(data, "totalWorkMinutes");
                var avg = Int(data, "averageWorkMinutes");
                var text = $"Here's the attendance for {name} {at}: {rows.Count} day{Plural(rows.Count)} recorded — {list}."
                    + (total > 0 ? $" They worked {Hours(total)} in total, about {Hours(avg)} a day on average." : "")
                    + (leave.Count > 0 ? " Approved leave: " + string.Join(", ", leave.Select(l => $"{Str(l, "leaveType")} {Date(l, "startDate")}–{Date(l, "endDate")}")) + "." : "")
                    + " Every day is listed in the table below.";
                return (WithNote(text), new AITable($"{Str(person, "employeeName")} · {when}",
                    ["Date", "Day", "In", "Out", "Worked", "Status", "Source"],
                    rows.Select(r => Row(Date(r, "attendanceDate"), Weekday(r, "attendanceDate"), Time(r, "inTime"), Time(r, "outTime"),
                        Int(r, "workMinutes") > 0 ? Hours(Int(r, "workMinutes")) : "—",
                        Str(r, "status") + (Bool(r, "isSuspicious") ? " ⚠" : ""), Str(r, "source"))).ToList(),
                    rows.Any(r => Bool(r, "isSuspicious")) ? "⚠ = flagged for HR to check" : null), none);
            }
            case "holidays":
            {
                var rows = Items(data, "holidays");
                var span = range is null ? "" : PeriodText(range);
                if (rows.Count == 0)
                {
                    var latest = Str(data, "latestHoliday");
                    return ($"There are no holidays {span}."
                        + (range is not null && latest != "—" && DateOnly.TryParse(latest, CultureInfo.InvariantCulture, out var l) && l < range.Start
                            ? $" The holiday calendar currently only goes up to {Day(l)}, so HR may not have added the later dates yet." : ""), null, none);
                }
                string Item(JsonElement h) => $"{Str(h, "name")} ({HolidayDay(h)})";
                IEnumerable<JsonElement> listed = d.Period == "upcoming" ? rows.Take(5) : rows;
                var names = listed.Select(Item).ToList();
                var list = names.Count > 1 ? string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1] : names[0];
                var text = d.Period == "upcoming"
                    ? $"The next holiday is {Item(rows[0])}." + (rows.Count > 1 ? $" After that: {string.Join(", ", rows.Skip(1).Take(4).Select(Item))}." : "")
                    : rows.Count == 1
                        ? $"There is 1 holiday {span}: {list}."
                        : $"There are {rows.Count} holidays {span}: {list}.";
                return (text, new AITable($"Holidays · {RangeText(range!)}", ["Date", "Day", "Holiday", "Type"],
                    rows.Select(h => Row(Date(h, "holidayDate"), Weekday(h), Str(h, "name"), Str(h, "holidayType"))).ToList(), null), none);
            }
            case "employee_directory":
            {
                var rows = Items(data, "employees");
                var who = Str(data, "search");
                var dept = d.Department;
                if (rows.Count == 0)
                    return (who != "—" ? $"I couldn't find an employee matching \"{who}\". Try the employee code (for example EMP0012) or a different spelling."
                        : "I couldn't find any employees for that.", null, none);
                string text;
                if (rows.Count == 1)
                {
                    var e = rows[0];
                    var title = Str(e, "designation");
                    var article = "aeiouAEIOU".Contains(title[0]) ? "an" : "a";
                    text = $"{Str(e, "employeeName")} ({Str(e, "employeeCode")}) is {article} {title} in {Str(e, "department")}."
                        + $" Email: {Str(e, "email")}, phone: {Str(e, "phoneNumber")}."
                        + (Str(e, "manager") != "—" ? $" Reports to {Str(e, "manager")}." : "")
                        + $" Joined on {Date(e, "dateOfJoining")} ({Str(e, "employmentType").ToLowerInvariant()}, {Str(e, "employmentStatus").ToLowerInvariant()}).";
                }
                else
                {
                    text = (who != "—" ? $"I found {rows.Count} employees matching \"{who}\"" : $"There are {rows.Count} employees")
                        + (dept is not null ? $" in {Str(rows[0], "department")}" : "") + "."
                        + (Bool(data, "limited") ? " Showing the first 50." : "") + " Here they are:";
                }
                return (text, new AITable("Employees", ["Code", "Employee", "Department", "Job title", "Email", "Phone", "Status"],
                    rows.Select(e => Row(Str(e, "employeeCode"), Str(e, "employeeName"), Str(e, "department"), Str(e, "designation"),
                        Str(e, "email"), Str(e, "phoneNumber"), Str(e, "employmentStatus"))).ToList(), null), none);
            }
            case "headcount":
            {
                var rows = Items(data, "departments");
                var total = Int(data, "total");
                if (total == 0) return ("I couldn't find any employees for that.", null, none);
                var text = rows.Count == 1
                    ? $"{Str(rows[0], "department")} has {total} employee{Plural(total)} ({Int(rows[0], "active")} active)."
                    : $"The company has {total} employee{Plural(total)} ({Int(data, "active")} active) across {rows.Count} departments."
                      + $" The largest is {Str(rows[0], "department")} with {Int(rows[0], "total")}.";
                return (text, new AITable("Headcount", ["Department", "Total", "Active", "Permanent", "Contract", "Probation", "Intern"],
                    rows.Select(r => Row(Str(r, "department"), Num(r, "total"), Num(r, "active"), Num(r, "permanent"),
                        Num(r, "contract"), Num(r, "probation"), Num(r, "intern"))).ToList(), null), none);
            }
            case "on_leave":
            {
                var rows = Items(data, "records");
                var span = range is null ? "" : PeriodText(range);
                if (rows.Count == 0) return ($"Nobody has approved leave {span}.", null, none);
                var people = rows.Select(r => Str(r, "employeeCode")).Distinct().Count();
                var text = $"{people} employee{Plural(people)} {(people == 1 ? "has" : "have")} approved leave {span}."
                    + (people <= 3 ? " " + string.Join(", ", rows.Select(r => Str(r, "employeeName")).Distinct()) + "." : "")
                    + (Bool(data, "limited") ? " Showing the first 100." : "");
                return (text, new AITable($"On leave · {RangeText(range!)}", ["Code", "Employee", "Department", "Leave type", "From", "To", "Days"],
                    rows.Select(r => Row(Str(r, "employeeCode"), Str(r, "employeeName"), Str(r, "department"), Str(r, "leaveType"),
                        Date(r, "startDate"), Date(r, "endDate"), Num(r, "totalDays"))).ToList(), null), none);
            }
            default:
                return ("The request was completed.", null, none);
        }
    }

    /// <summary>Policy answers quote the best-matching paragraph of the approved policy text (no model call).</summary>
    private static (string, AITable?, IReadOnlyList<AIReportReference>) ComposePolicy(JsonElement data, string? search)
    {
        var policies = Items(data, "policies");
        if (policies.Count == 0)
        {
            var unapproved = Items(data, "unapproved");
            if (unapproved.Count == 0)
                return ($"No HR policy matching \"{search}\" was found.", null, Array.Empty<AIReportReference>());
            var names = string.Join(", ", unapproved.Select(p => $"{Str(p, "title")} ({Str(p, "policyCode")}, {Str(p, "approvalStatus")})"));
            return ($"I found {names}, but it hasn't been approved yet, so I can't quote it. " +
                    "You can read the draft on the HR Policies page, or ask HR when it will be approved.",
                null, Array.Empty<AIReportReference>());
        }

        var words = (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => w.Length > 2).Select(w => w.ToLowerInvariant()).ToArray();
        int Hits(string text) => words.Sum(w => CountOf(text.ToLowerInvariant(), w));

        var best = policies.OrderByDescending(p => Hits(Str(p, "title")) * 10 + Hits(Str(p, "content"))).First();
        var paragraphs = Str(best, "content").Split(["\r\n\r\n", "\n\n", "\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var excerpt = paragraphs.OrderByDescending(Hits).ThenByDescending(p => p.Length).FirstOrDefault() ?? "";
        if (excerpt.Length > 700) excerpt = excerpt[..excerpt.LastIndexOf(' ', 690)] + "...";

        var sample = Bool(best, "isSample") ? " This is a SAMPLE POLICY, not a company-approved policy." : "";
        var answer = $"Here's what the {Str(best, "title")} says:\n\"{excerpt}\"\n(Policy {Str(best, "policyCode")}, version {Str(best, "currentVersion")}, effective {Date(best, "effectiveDate")}.){sample}".Trim();
        var table = policies.Count > 1
            ? new AITable("Matching policies", ["Code", "Title", "Category", "Version", "Effective"],
                policies.Select(p => Row(Str(p, "policyCode"), Str(p, "title"), Str(p, "name"), Str(p, "currentVersion"), Date(p, "effectiveDate"))).ToList(), null)
            : null;
        return (answer, table, Array.Empty<AIReportReference>());
    }

    /// <summary>Every data answer is written by the model, except a download link (nothing to explain).</summary>
    private bool ShouldWrite(string tool) =>
        !string.IsNullOrWhiteSpace(_options.WriterModel) && tool != "attendance_report";

    private static readonly string[] ListWords = ["give me all", "show all", "show me all", "list all", "list of", "list the", "all records", "all attendance", "every record", "full list", "all the records"];

    /// <summary>
    /// "Give me all attendance for Dilani": the answer is the full table plus the checked summary. The writer would
    /// only copy rows (slow, and where small models make mistakes), so it is skipped unless a question is also asked.
    /// </summary>
    private static bool AsksForFullList(string message)
    {
        var m = message.ToLowerInvariant();
        string[] questionWords = ["?", "who", "why", "which", "how many", "how much", "was ", "were ", "did ", "most", "least", "best", "worst"];
        return ListWords.Any(m.Contains) && !questionWords.Any(m.Contains);
    }

    /// <summary>"late arrivals, department Finance, employee Kasun" (what was looked up, for the writer).</summary>
    private static string LookupText(RouterDecision d, string status)
    {
        var what = status.Replace("Checking ", "").Replace("Searching ", "").Replace("Looking up ", "")
            .Replace("Reading ", "").Replace("Counting ", "").TrimEnd('.');
        var parts = new List<string> { what };
        if (d.Department is not null) parts.Add($"department \"{d.Department}\"");
        if (d.Employee is not null) parts.Add($"employee \"{d.Employee}\"");
        if (d.Status is not null) parts.Add($"status {d.Status}");
        if (d.Search is not null) parts.Add($"search \"{d.Search}\"");
        return string.Join(", ", parts);
    }

    private static bool IsStaff(ClaimsPrincipal user) =>
        user.Claims.Any(c => c.Type == ClaimTypes.Role && Policies.HrStaffRoles.Contains(c.Value));

    private static string HelpText(ClaimsPrincipal user, string? firstName)
    {
        var hello = string.IsNullOrWhiteSpace(firstName) ? "Sure!" : $"Sure, {firstName}!";
        var text = new StringBuilder($"{hello} Just ask me in your own words. For example:\n");
        if (IsStaff(user))
        {
            text.Append("• Who came in before 9 today?\n");
            text.Append("• Who was late in Finance last week?\n");
            text.Append("• How was attendance this month?\n");
            text.Append("• Show pending leave requests.\n");
            text.Append("• Who is on leave today?\n");
            text.Append("• How many employees are in IT?\n");
            text.Append("• What is EMP0012's phone number?\n");
        }
        text.Append("• What holidays are there this month?\n");
        text.Append("• How many leave days do I have left?\n");
        text.Append("• What does the annual leave policy say?");
        return text.ToString();
    }

    /// <summary>Plain-language versions of the tool errors.</summary>
    private static string FriendlyError(string? error, ClaimsPrincipal user) => error switch
    {
        "You are not authorized to use this operation." =>
            "Sorry, that information is only available to HR staff. I can help you with your own leave balance, your leave requests, holidays and HR policies.",
        "No employee identity is linked to this account." =>
            "Your account isn't linked to an employee record, so there's no personal leave balance to show. Try signing in with your employee account.",
        "The requested department was not found." =>
            "I couldn't find that department. Could you check the name and try again?",
        null => "Sorry, I couldn't get that information right now. Please try again.",
        _ when IsStaff(user) => $"Sorry, I couldn't get that information: {error}",
        _ => "Sorry, I couldn't get that information right now. Please try again.",
    };

    /// <summary>Employee first name for a personal greeting; null for accounts without an employee record (e.g. sysadmin).</summary>
    private async Task<string?> FirstNameAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        if (int.TryParse(user.FindFirst("employee_id")?.Value, out var employeeId))
        {
            var name = await _db.Employees.AsNoTracking().Where(e => e.Id == employeeId).Select(e => e.FirstName).FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        return null;
    }

    // ------------------------------------------------------------------ JSON / formatting helpers

    private static IReadOnlyList<JsonElement> Items(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array
            ? a.EnumerateArray().ToList()
            : [];

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
            ? (v.ValueKind == JsonValueKind.String ? v.GetString() ?? "—" : v.ToString())
            : "—";

    private static int Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : 0;

    private static decimal Dec(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var n) ? n : 0;

    private static string Num(JsonElement e, string name) => Dec(e, name).ToString("0.#", En);

    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private static string Date(JsonElement e, string name) =>
        DateOnly.TryParse(Str(e, name)[..Math.Min(10, Str(e, name).Length)], CultureInfo.InvariantCulture, out var d) ? Day(d) : "—";

    private static string Time(JsonElement e, string name)
    {
        var s = Str(e, name);
        return s.Length >= 5 && s[2] == ':' ? s[..5] : "—";
    }

    private static IReadOnlyList<string> Row(params string[] cells) => cells;

    private static string Day(DateOnly d) => d.ToString("d MMM yyyy", En);

    private static readonly string[] MonthNames = ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

    /// <summary>
    /// A single date written in the user's message: "today", "yesterday", "day before yesterday", "2026-12-08",
    /// "8/12/2026" (day/month, Sri Lankan style), "8 Dec", "8th of December 2026", "Dec 8", "on Monday" (the most recent one).
    /// Without a year, the most recent such date is used (never in the future).
    /// </summary>
    internal static DateOnly? DateInText(string text, DateOnly today)
    {
        var t = text.ToLowerInvariant();
        if (t.Contains("day before yesterday")) return today.AddDays(-2);
        if (t.Contains("yesterday")) return today.AddDays(-1);

        var iso = System.Text.RegularExpressions.Regex.Match(t, @"\b(\d{4})-(\d{1,2})-(\d{1,2})\b");
        if (iso.Success && TryDate(int.Parse(iso.Groups[1].Value), int.Parse(iso.Groups[2].Value), int.Parse(iso.Groups[3].Value), out var d1)) return d1;

        var slash = System.Text.RegularExpressions.Regex.Match(t, @"\b(\d{1,2})[/.](\d{1,2})[/.](\d{4})\b");
        if (slash.Success && TryDate(int.Parse(slash.Groups[3].Value), int.Parse(slash.Groups[2].Value), int.Parse(slash.Groups[1].Value), out var d2)) return d2;

        const string month = @"(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?";
        var dayFirst = System.Text.RegularExpressions.Regex.Match(t, @"\b(\d{1,2})(?:st|nd|rd|th)?\s+(?:of\s+)?" + month + @"(?:,?\s+(\d{4}))?");
        var monthFirst = System.Text.RegularExpressions.Regex.Match(t, @"\b" + month + @"\s+(\d{1,2})(?:st|nd|rd|th)?\b(?:,?\s+(\d{4}))?");
        if (dayFirst.Success) return Resolve(int.Parse(dayFirst.Groups[1].Value), dayFirst.Groups[2].Value, dayFirst.Groups[3].Value);
        if (monthFirst.Success) return Resolve(int.Parse(monthFirst.Groups[2].Value), monthFirst.Groups[1].Value, monthFirst.Groups[3].Value);

        var weekday = System.Text.RegularExpressions.Regex.Match(t, @"\b(monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b");
        if (weekday.Success)
        {
            var target = Enum.Parse<DayOfWeek>(weekday.Value, ignoreCase: true);
            var back = ((int)today.DayOfWeek - (int)target + 7) % 7;
            return today.AddDays(-back);
        }
        if (t.Contains("today")) return today;
        return null;

        DateOnly? Resolve(int day, string monthText, string yearText)
        {
            var m = Array.IndexOf(MonthNames, monthText[..3]) + 1;
            if (!string.IsNullOrEmpty(yearText)) return TryDate(int.Parse(yearText), m, day, out var exact) ? exact : null;
            if (!TryDate(today.Year, m, day, out var thisYear)) return null;
            return thisYear > today && TryDate(today.Year - 1, m, day, out var lastYear) ? lastYear : thisYear;
        }

        static bool TryDate(int y, int m, int d, out DateOnly date)
        {
            date = default;
            if (y is < 2000 or > 2100 || m is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(y, m)) return false;
            date = new DateOnly(y, m, d);
            return true;
        }
    }

    private static string RangeText(DateRange r) =>
        r.Start == r.End ? Day(r.Start)
        : r.Start.Year == r.End.Year && r.Start.Month == r.End.Month ? $"{r.Start.Day}–{Day(r.End)}"
        : r.Start.Year == r.End.Year ? $"{r.Start.ToString("d MMM", En)} – {Day(r.End)}"
        : $"{Day(r.Start)} – {Day(r.End)}";

    /// <summary>"in December 2026", "in 2026", "on 9 Dec 2026" or "from 7–13 Dec 2026", for calendar answers.</summary>
    private static string PeriodText(DateRange r)
    {
        if (r.Start == r.End) return $"on {Day(r.Start)}";
        if (r.Start.Day == 1 && r.End == r.Start.AddMonths(1).AddDays(-1))
            return $"in {r.Start.ToString("MMMM yyyy", En)}";
        if (r.Start is { Month: 1, Day: 1 } && r.End == new DateOnly(r.Start.Year, 12, 31)) return $"in {r.Start.Year}";
        return $"from {RangeText(r)}";
    }

    private static string Weekday(JsonElement h, string name = "holidayDate") =>
        DateOnly.TryParse(Str(h, name), CultureInfo.InvariantCulture, out var d) ? d.ToString("dddd", En) : "—";

    /// <summary>"Wednesday 23 Dec".</summary>
    private static string HolidayDay(JsonElement h) =>
        DateOnly.TryParse(Str(h, "holidayDate"), CultureInfo.InvariantCulture, out var d) ? d.ToString("dddd d MMM", En) : "—";

    private static string Plural(int n) => n == 1 ? "" : "s";

    /// <summary>"8h 15m".</summary>
    private static string Hours(int minutes) => minutes % 60 == 0 ? $"{minutes / 60}h" : $"{minutes / 60}h {minutes % 60:00}m";

    private static int CountOf(string text, string word)
    {
        var count = 0;
        for (var i = text.IndexOf(word, StringComparison.Ordinal); i >= 0; i = text.IndexOf(word, i + word.Length, StringComparison.Ordinal)) count++;
        return count;
    }

    // ------------------------------------------------------------------ conversation + audit

    /// <summary>The user's conversation with that id, or a new conversation ("New chat" sends no id).</summary>
    private async Task<AIConversation> GetOrCreateConversationAsync(int userId, string? conversationId, CancellationToken ct)
    {
        if (userId <= 0) throw new InvalidOperationException("Authenticated user ID is required.");
        if (Guid.TryParse(conversationId, out var id))
        {
            var owned = await _db.AIConversations.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId && c.IsActive, ct);
            if (owned is not null) return owned;
        }

        var conversation = new AIConversation
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            IsActive = true,
            CreatedAt = SriLankaTime.Now,
            UpdatedAt = SriLankaTime.Now,
        };
        _db.AIConversations.Add(conversation);
        await _db.SaveChangesAsync(ct);
        return conversation;
    }

    private async Task<long> SaveMessageAsync(Guid conversationId, string role, string content, AIMessageMetadata? metadata, CancellationToken ct)
    {
        var message = new AIMessage
        {
            ConversationId = conversationId,
            Role = role,
            Content = content.Length > 4000 ? content[..4000] : content,
            Timestamp = SriLankaTime.Now,
            Metadata = metadata is null ? null : JsonSerializer.Serialize(metadata, Web),
        };
        _db.AIMessages.Add(message);
        var conversation = await _db.AIConversations.FirstAsync(c => c.Id == conversationId, ct);
        conversation.UpdatedAt = SriLankaTime.Now;
        await _db.SaveChangesAsync(ct);
        return message.Id;
    }

    private async Task AuditAsync(int userId, string action, string entityId, string? details, CancellationToken ct)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId > 0 ? userId : null,
            Action = action,
            EntityName = "AI",
            EntityId = entityId,
            Details = details,
            IpAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            Timestamp = SriLankaTime.Now,
        });
        await _db.SaveChangesAsync(ct);
    }
}
