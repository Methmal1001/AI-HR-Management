using System.Globalization;
using System.Text.Json;

namespace HRManagement.API.Services.AI;

/// <summary>What the model decided: which HR tool to run and with which filters. Dates are resolved by the backend.</summary>
public sealed record RouterDecision(
    string Tool,
    string? Period,
    DateOnly? From,
    DateOnly? To,
    string? Department,
    string? Employee,
    string? Status,
    int? Year,
    string? Search,
    string? Reply,
    TimeOnly? InTime = null,
    TimeOnly? OutTime = null,
    string? Note = null);

/// <summary>
/// The model's only job is to turn a question into a short JSON command (about 20 output tokens).
/// The system prompt is a constant so Ollama can keep it in its prompt cache; only the last line (today's date)
/// changes once a day. The backend runs the tool and writes the answer itself, so no second model call is needed.
/// </summary>
public static class AIQuestionRouter
{
    public static readonly string[] Tools =
    [
        "attendance_summary", "early_arrivals", "late_arrivals", "missing_attendance", "department_summary",
        "attendance_report", "employee_attendance", "my_leave_balance", "leave_applications", "policy_search", "holidays", "employee_directory",
        "headcount", "on_leave", "add_attendance", "help", "chat",
    ];

    public static readonly string[] Periods =
    [
        "today", "yesterday", "this_week", "last_week", "next_week", "this_month", "last_month", "next_month",
        "last_30_days", "this_year", "next_year", "upcoming", "dates",
    ];

    public static readonly string[] LeaveStatuses = ["Pending", "Approved", "Rejected", "Cancelled"];

    /// <summary>Values the model sometimes writes instead of leaving a field out.</summary>
    private static readonly string[] EmptyWords = ["none", "null", "n/a", "na", "nil", "-", "no", "unknown", "not specified"];

    private const string Instructions = """
        You are the friendly AI HR Assistant of a company's HR portal. For every message, reply with one JSON command only.
        For HR data questions choose a tool; the system looks up the data and answers. For conversation use "chat".

        Tools:
        - attendance_summary: company or department attendance totals by status (present, late, absent, on leave, half day)
        - employee_attendance: ONE employee's attendance day by day (clock-in, clock-out, hours, status, leave taken);
          put the employee name or code in "employee"
        - early_arrivals: employees who clocked in before 09:00
        - late_arrivals: employees marked late
        - missing_attendance: records with a missing clock-in or clock-out
        - department_summary: attendance per department for a month
        - attendance_report: create an Excel file of early arrivals
        - my_leave_balance: the user's own remaining leave days
        - leave_applications: leave requests and their status
        - policy_search: find an HR policy; put 1 to 3 keywords in "search"
        - holidays: public, bank, mercantile and Poya holidays (how many, which, when is the next holiday)
        - employee_directory: find employees and their details (department, job title, email, phone, manager);
          put a name or employee code in "employee", or list a department's staff with "department"
        - headcount: how many employees the company or a department has
        - on_leave: who is (or was, or will be) on approved leave on a day or in a period
        - add_attendance: add (record, enter, mark) an attendance record for an employee. Put the employee code or
          name in "employee", the day in "period" or "from", and the clock times in "in_time" / "out_time" (24-hour HH:mm).
          The system asks the user to confirm before anything is saved.
        - help: the user asks what you can do or which questions they can ask
        - chat: greetings, thanks, small talk, questions about you or how to use you, and anything outside HR;
          write your answer in "reply"

        Fields (only "tool" is required; leave out anything the user did not mention):
        - period: today, yesterday, this_week, last_week, next_week, this_month, last_month, next_month, last_30_days,
          this_year, next_year, upcoming (from today onwards), dates
        - from, to: YYYY-MM-DD, only when the user names exact dates or a month (then period is "dates")
        - department: department name; employee: employee code or name
        - status: Pending, Approved, Rejected or Cancelled
        - year: a year for leave balances; search: policy keywords
        - reply: only for "chat": a warm, simple reply of one or two short sentences, in plain everyday English
        - in_time, out_time: clock-in / clock-out as HH:mm (24-hour); note: a short reason for an added record

        Rules:
        - When the user names a person (or a code like EMP0012), ALWAYS put it in "employee". For that person's attendance,
          hours or records use employee_attendance; for only their late days use late_arrivals with "employee".
        - Any question that mentions a policy, rule, procedure or entitlement uses policy_search, even if it mentions leave.
        - my_leave_balance is only for the user's own remaining or used leave days.
        - If the message starts with "Previous question:", use it only to fill in details missing from the new question.
        - The message may start with "User: <first name>". You may greet the user by that name in a chat reply.
        - A chat reply must never contain employee names, numbers, dates, attendance, leave balances or policy rules:
          those always come from a tool. If you are unsure, use a tool or say what you can help with.
        - Never answer "I'm not sure" in a chat reply for an HR question: pick the closest tool instead.
        - Outside HR (jokes, poems, coding, news): reply kindly that you only help with HR topics.

        Examples:
        Q: Who came before 9 today? => {"tool":"early_arrivals","period":"today"}
        Q: late arrivals in the IT department last week => {"tool":"late_arrivals","period":"last_week","department":"IT"}
        Q: Give me this month's attendance summary => {"tool":"attendance_summary","period":"this_month"}
        Q: missing punches from 2026-11-01 to 2026-11-15 => {"tool":"missing_attendance","period":"dates","from":"2026-11-01","to":"2026-11-15"}
        Q: How many leave days do I have left? => {"tool":"my_leave_balance"}
        Q: show pending leave requests => {"tool":"leave_applications","status":"Pending"}
        Q: what is the maternity leave policy => {"tool":"policy_search","search":"maternity leave"}
        Q: Find the annual leave policy. => {"tool":"policy_search","search":"annual leave"}
        Q: what are the rules for working from home => {"tool":"policy_search","search":"work from home"}
        Q: give me all attendance in this month for this user, Dilani => {"tool":"employee_attendance","period":"this_month","employee":"Dilani"}
        Q: show EMP0015 attendance last week => {"tool":"employee_attendance","period":"last_week","employee":"EMP0015"}
        Q: how many hours did Kasun Perera work this month? => {"tool":"employee_attendance","period":"this_month","employee":"Kasun Perera"}
        Q: how many times was Nimal late this month? => {"tool":"late_arrivals","period":"this_month","employee":"Nimal"}
        Q: Previous question: attendance this month for Dilani. New question: i want only this user's records => {"tool":"employee_attendance","period":"this_month","employee":"Dilani"}
        Q: okay, what are the holidays in this month? => {"tool":"holidays","period":"this_month"}
        Q: how many holidays have in this month => {"tool":"holidays","period":"this_month"}
        Q: when is the next holiday? => {"tool":"holidays","period":"upcoming"}
        Q: list all Poya days this year => {"tool":"holidays","period":"this_year"}
        Q: what is Kasun Perera's phone number? => {"tool":"employee_directory","employee":"Kasun Perera"}
        Q: who works in the Finance department? => {"tool":"employee_directory","department":"Finance"}
        Q: details of EMP0021 => {"tool":"employee_directory","employee":"EMP0021"}
        Q: how many employees do we have? => {"tool":"headcount"}
        Q: headcount of IT => {"tool":"headcount","department":"IT"}
        Q: who is on leave today? => {"tool":"on_leave","period":"today"}
        Q: who will be on leave next week in HR? => {"tool":"on_leave","period":"next_week","department":"HR"}
        Q: Generate an attendance report for last month => {"tool":"attendance_report","period":"last_month"}
        Q: add attendance for EMP0012 today, in 08:30 out 17:15 => {"tool":"add_attendance","employee":"EMP0012","period":"today","in_time":"08:30","out_time":"17:15"}
        Q: Kasun forgot to clock in yesterday, he came at 8.45am and left at 5.30pm => {"tool":"add_attendance","employee":"Kasun","period":"yesterday","in_time":"08:45","out_time":"17:30","note":"Forgot to clock in"}
        Q: record clock-in 09:10 for EMP0033 on 2026-12-04 => {"tool":"add_attendance","employee":"EMP0033","period":"dates","from":"2026-12-04","in_time":"09:10"}
        Q: department attendance for November 2026 => {"tool":"department_summary","period":"dates","from":"2026-11-01","to":"2026-11-30"}
        Q: Previous question: late arrivals this week. New question: and for Finance? => {"tool":"late_arrivals","period":"this_week","department":"Finance"}
        Q: User: Sanduni
        hi => {"tool":"chat","reply":"Hi Sanduni! I'm your HR assistant. Ask me about attendance, leave or HR policies."}
        Q: good morning => {"tool":"chat","reply":"Good morning! How can I help you with HR today?"}
        Q: thank you => {"tool":"chat","reply":"You're welcome! Just ask if you need anything else."}
        Q: how can I get better answers from you? => {"tool":"chat","reply":"Ask one thing at a time and mention the period or department, for example: late arrivals in Finance last week."}
        Q: tell me a joke => {"tool":"chat","reply":"I'd love to help, but I only know HR topics. Try asking about attendance, leave or policies."}
        Q: what can you do? => {"tool":"help"}
        """;

    /// <summary>Constant instructions + today's date as the very last line (only that line changes, once a day).</summary>
    public static string SystemPrompt(DateOnly today) =>
        Instructions + "\n\nToday is " + today.ToString("yyyy-MM-dd (dddd)", CultureInfo.InvariantCulture) + ".";

    private static readonly string[] FollowUpStarts =
    [
        "and ", "what about", "how about", "same ", "also ", "only ", "just ", "now ", "for ", "in the ", "last ", "this ",
        "yesterday", "today", "but ", "i want only", "i need only", "i want just", "show only", "no,", "no ", "not ",
    ];

    /// <summary>Words that point back at something named earlier ("this user", "his", "them").</summary>
    private static readonly string[] BackReferences =
    [
        "this user", "that user", "this employee", "that employee", "same user", "same employee", "same person",
        " him", " her ", " her'", " his ", " he ", " she ", " them", " their ", "that one", "same period",
    ];

    /// <summary>
    /// The previous question is added only for follow-ups ("and for Finance?", "only this user's records"); for a
    /// complete question it would only distract the model (and cost reading time).
    /// </summary>
    public static string UserMessage(string question, string? previousQuestion, string? firstName)
    {
        var q = question.Trim();
        var text = IsFollowUp(q, previousQuestion) ? $"Previous question: {previousQuestion}\nNew question: {q}" : q;
        return string.IsNullOrWhiteSpace(firstName) ? text : $"User: {firstName}\n{text}";
    }

    /// <summary>True when the question only makes sense together with the previous one.</summary>
    public static bool IsFollowUp(string question, string? previousQuestion)
    {
        if (string.IsNullOrWhiteSpace(previousQuestion)) return false;
        var q = question.Trim();
        var padded = " " + q.ToLowerInvariant() + " ";
        return FollowUpStarts.Any(s => q.StartsWith(s, StringComparison.OrdinalIgnoreCase)) ||
               BackReferences.Any(r => padded.Contains(r, StringComparison.Ordinal));
    }

    /// <summary>JSON schema passed to Ollama's "format": the sampler can only produce valid commands.</summary>
    public static object Schema() => new
    {
        type = "object",
        properties = new Dictionary<string, object>
        {
            ["tool"] = new { type = "string", @enum = Tools },
            ["period"] = new { type = "string", @enum = Periods },
            ["from"] = new { type = "string" },
            ["to"] = new { type = "string" },
            ["department"] = new { type = "string" },
            ["employee"] = new { type = "string" },
            ["status"] = new { type = "string", @enum = LeaveStatuses },
            ["year"] = new { type = "integer" },
            ["search"] = new { type = "string" },
            ["reply"] = new { type = "string" },
            ["in_time"] = new { type = "string" },
            ["out_time"] = new { type = "string" },
            ["note"] = new { type = "string" },
        },
        required = new[] { "tool" },
    };

    public static RouterDecision? Parse(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;
        try
        {
            using var json = JsonDocument.Parse(content);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            string? Text(string name, int max = 100)
            {
                if (!root.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.String) return null;
                var s = v.GetString()?.Trim();
                if (string.IsNullOrEmpty(s) || EmptyWords.Contains(s, StringComparer.OrdinalIgnoreCase)) return null;
                return s.Length > max ? s[..max] : s;
            }
            DateOnly? Date(string name) =>
                DateOnly.TryParseExact(Text(name), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
            TimeOnly? Clock(string name) =>
                TimeOnly.TryParse(Text(name, 20), CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;

            var tool = Text("tool");
            if (tool is null || !Tools.Contains(tool)) return null;
            var period = Text("period");
            if (period is not null && !Periods.Contains(period)) period = null;
            var status = Text("status");
            if (status is not null && !LeaveStatuses.Contains(status)) status = null;
            int? year = root.TryGetProperty("year", out var y) && y.TryGetInt32(out var yv) && yv is >= 2000 and <= 2100 ? yv : null;

            return new RouterDecision(tool, period, Date("from"), Date("to"), Text("department"), Text("employee"),
                status, year, Text("search"), Text("reply", 500), Clock("in_time"), Clock("out_time"), Text("note", 200));
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
