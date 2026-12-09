using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HRManagement.API.Services.AI;

/// <summary>
/// The "answer" step of the agent: the database rows a tool returned are turned into compact FACTS, and the writer
/// model reads them and answers the user's actual question in its own words. The system prompt is a constant so
/// Ollama keeps it cached; only the facts and the question are read for each answer.
/// </summary>
public static partial class AIAnswerWriter
{
    public const string SystemPrompt = """
        You are the HR assistant of a company's HR portal, talking to an HR colleague.
        You receive FACTS that were just read from the HR database, then the user's QUESTION.
        Answer the QUESTION using only the FACTS.

        How to answer:
        - Answer exactly what was asked, first. Plain, friendly, simple English.
        - Usually 1 to 4 short sentences. Use short bullet points only for a list of up to 8 items.
        - The "Summary" and "Calculated" lines are already worked out correctly (highest, lowest, totals, counts):
          use them for questions like most, least, longest, earliest or how many. Do not calculate these yourself.
        - If there is a "Note" line, mention it first (for example that another date was used).
        - If the question compares with another period, "usual" levels or a trend that is not in the FACTS, say you only
          have the figures for this period and suggest asking about the other period. Never make up comparison numbers.
        - Copy names, employee codes, dates, times and numbers exactly as written in the FACTS.
        - Write complete sentences. Never copy "name: value" lines or column headers from the FACTS.
        - Refer to people by name (or "they"). Never guess anyone's gender: do not use he, she, his or her.
        - When the user asks "which", "who" or "what", name them (for example the holiday names and dates).
        - Never invent or guess anything that is not in the FACTS.
        - If the FACTS do not answer the question, say clearly what you could not find, then suggest what to ask instead.
        - Every row is shown to the user in a table directly under your answer, even when they ask for "all" records.
          So never list or copy the rows one by one: summarise them using the Summary and Calculated lines, name the
          few rows that matter (for example the late or missing days, or the top 3), and say the full list is in the table.
        - Do not repeat the question.
        - Do not mention facts, data, JSON, tools or the database. No greeting, no sign-off.
        """;

    /// <summary>Sent through the answer stream when the live text is discarded (the page then clears it).</summary>
    public const string ResetDraft = "\u0000reset";

    /// <summary>Fields that only add noise for the reader.</summary>
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase)
    {
        "id", "isSample", "sourceDocument", "limited", "candidates", "unapproved", "reportId", "downloadUrl",
        "count", "latestHoliday", "search", "start", "end", "from", "to", "firstAvailable", "lastAvailable", "cutoff",
    };

    /// <summary>
    /// True when the result holds rows to read. Without rows (nothing found, a draft policy, a name that matches several
    /// people) the checked template answer says it better, so the writer is not used.
    /// </summary>
    public static bool HasRows(JsonElement data) =>
        data.ValueKind == JsonValueKind.Object && data.EnumerateObject().Any(p =>
            !Skipped.Contains(p.Name) &&
            ((p.Value.ValueKind == JsonValueKind.Array && p.Value.GetArrayLength() > 0) ||
             (p.Value.ValueKind == JsonValueKind.Object && HasRows(p.Value))));

    public static string UserMessage(string question, string? previousQuestion, DateOnly today, string lookup,
        string? period, string? note, string summary, JsonElement data, int maxChars)
    {
        var text = new StringBuilder();
        text.Append("FACTS\n");
        text.Append("Today: ").Append(today.ToString("yyyy-MM-dd (dddd)", CultureInfo.InvariantCulture)).Append('\n');
        text.Append("Looked up: ").Append(lookup).Append('\n');
        if (!string.IsNullOrWhiteSpace(period)) text.Append("Period: ").Append(period).Append('\n');
        if (!string.IsNullOrWhiteSpace(note)) text.Append("Note: ").Append(note).Append('\n');
        if (note is not null && summary.StartsWith(note, StringComparison.Ordinal)) summary = summary[note.Length..].TrimStart();
        text.Append("Summary: ").Append(summary.Replace('\n', ' ')).Append('\n');

        var budget = Math.Max(600, maxChars - text.Length);
        var body = new StringBuilder();
        Write(body, null, data, budget, 0);
        text.Append(body.Length > budget ? body.ToString(0, budget) + " …(more rows in the table)" : body.ToString());

        text.Append("\n\n");
        if (!string.IsNullOrWhiteSpace(previousQuestion)) text.Append("PREVIOUS QUESTION: ").Append(previousQuestion).Append('\n');
        text.Append("QUESTION: ").Append(question);
        return text.ToString();
    }

    private static void Write(StringBuilder sb, string? name, JsonElement e, int budget, int depth)
    {
        if (sb.Length > budget || depth > 3) return;
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                var scalars = new List<string>();
                var nested = new List<JsonProperty>();
                foreach (var p in e.EnumerateObject())
                {
                    if (Skipped.Contains(p.Name) || p.Name.EndsWith("Id", StringComparison.Ordinal)) continue;
                    if (p.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array) nested.Add(p);
                    else scalars.Add($"{Label(p.Name)}: {Cell(p.Name, p.Value, budget / 2)}");
                }
                if (scalars.Count > 0)
                    sb.Append(name is null ? "Totals: " : Label(name) + ": ").Append(string.Join("; ", scalars)).Append('\n');
                foreach (var p in nested) Write(sb, p.Name, p.Value, budget, depth + 1);
                break;

            case JsonValueKind.Array:
                var items = e.EnumerateArray().ToList();
                if (items.Count == 0)
                {
                    if (name is not null) sb.Append(Label(name)).Append(": none\n");
                    break;
                }
                if (items[0].ValueKind != JsonValueKind.Object)
                {
                    sb.Append(Label(name ?? "values")).Append(": ")
                      .Append(string.Join(", ", items.Select(i => Value(i, 200)))).Append('\n');
                    break;
                }
                var columns = items[0].EnumerateObject()
                    .Where(p => !Skipped.Contains(p.Name) && !p.Name.EndsWith("Id", StringComparison.Ordinal) &&
                                p.Value.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array))
                    .Select(p => p.Name).ToList();
                sb.Append(Label(name ?? "rows")).Append($" ({items.Count} row{(items.Count == 1 ? "" : "s")}):\n");
                if (items.Count > 1) Stats(sb, items, columns);
                sb.Append(string.Join(" | ", columns.Select(Label))).Append('\n');
                var shown = 0;
                foreach (var item in items)
                {
                    if (sb.Length > budget) break;
                    sb.Append(string.Join(" | ", columns.Select(c =>
                        item.TryGetProperty(c, out var v) ? Cell(c, v, budget / 2) : "-"))).Append('\n');
                    shown++;
                }
                if (shown < items.Count) sb.Append($"…and {items.Count - shown} more rows (in the table)\n");
                break;

            default:
                sb.Append(Label(name ?? "value")).Append(": ").Append(Value(e, budget / 2)).Append('\n');
                break;
        }
    }

    /// <summary>
    /// Checks a written answer before it is shown. Returns why it should not be used, or null when it is fine:
    /// cut off at the length limit, rows copied one by one (where small models make mistakes), or a number that
    /// appears nowhere in the facts (an invented figure).
    /// </summary>
    public static string? Check(string answer, string facts, bool cutOff)
    {
        if (cutOff) return "the answer was cut off at the length limit";
        var listLines = answer.Split('\n').Count(l => ListLine().IsMatch(l));
        if (listLines > 5) return $"it listed {listLines} rows";
        var factNumbers = new HashSet<string>(Numbers().Matches(facts).Select(m => m.Value.TrimStart('0')));
        var invented = Numbers().Matches(answer).Select(m => m.Value.TrimStart('0'))
            .Where(n => n.Length > 0 && !factNumbers.Contains(n)).Distinct().ToList();
        return invented.Count > 0 ? $"numbers not in the data: {string.Join(", ", invented.Take(5))}" : null;
    }

    [GeneratedRegex(@"^\s*([-*•]|\d+[.)])\s+")]
    private static partial Regex ListLine();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Numbers();

    private static readonly (string From, string To)[] NeutralWords =
    [
        ("he was", "they were"), ("she was", "they were"), ("he is", "they are"), ("she is", "they are"),
        ("he has", "they have"), ("she has", "they have"), ("he does", "they do"), ("she does", "they do"),
        ("he", "they"), ("she", "they"), ("his", "their"), ("him", "them"), ("her", "their"), ("hers", "theirs"),
    ];

    /// <summary>
    /// The model was told never to guess anyone's gender, but small models still write "he"/"she": this turns
    /// those words into "they" / "their" in the saved answer.
    /// </summary>
    public static string Neutral(string text)
    {
        foreach (var (from, to) in NeutralWords)
            text = Regex.Replace(text, $@"\b{from}\b", m => char.IsUpper(m.Value[0]) ? char.ToUpper(to[0]) + to[1..] : to,
                RegexOptions.IgnoreCase);
        return text;
    }

    /// <summary>Columns that are counted ("most frequent"), when values repeat.</summary>
    private static readonly string[] Countable = ["employeeName", "department", "status", "leaveType", "holidayType", "designation", "shift", "employmentType"];

    /// <summary>
    /// Pre-calculated highest / lowest / total / most frequent values, so the model only has to read them
    /// (small models are unreliable at finding a maximum across many rows).
    /// </summary>
    private static void Stats(StringBuilder sb, List<JsonElement> items, List<string> columns)
    {
        var who = columns.FirstOrDefault(c => c.Equals("employeeName", StringComparison.OrdinalIgnoreCase))
            ?? columns.FirstOrDefault(c => c.EndsWith("Name", StringComparison.Ordinal) || c is "name" or "title" or "department")
            ?? columns.FirstOrDefault(c => c.EndsWith("Date", StringComparison.Ordinal));
        string Who(IEnumerable<JsonElement> rows)
        {
            if (who is null) return "";
            var names = rows.Select(r => r.TryGetProperty(who, out var v) ? Value(v, 60) : "-").Distinct().ToList();
            return " (" + string.Join(", ", names.Take(5)) + (names.Count > 5 ? $" and {names.Count - 5} more" : "") + ")";
        }

        var lines = new List<string>();
        foreach (var c in columns)
        {
            var values = items.Select(i => (Row: i, Has: i.TryGetProperty(c, out var v), V: v)).Where(x => x.Has).ToList();
            if (values.Count < 2) continue;
            if (values.All(x => x.V.ValueKind == JsonValueKind.Number) && !c.EndsWith("Code", StringComparison.Ordinal) && c != "year")
            {
                var nums = values.Select(x => (x.Row, N: x.V.GetDecimal())).ToList();
                var max = nums.Max(x => x.N);
                var min = nums.Min(x => x.N);
                string F(decimal n) => IsMinutes(c) ? Hours((int)n) : n.ToString("0.##", CultureInfo.InvariantCulture);
                if (max == min) { lines.Add($"{Label(c)}: all {F(max)}"); continue; }
                lines.Add($"{Label(c)}: highest {F(max)}{Who(nums.Where(x => x.N == max).Select(x => x.Row))}, " +
                          $"lowest {F(min)}{Who(nums.Where(x => x.N == min).Select(x => x.Row))}, total {F(nums.Sum(x => x.N))}");
            }
            else if (values.All(x => x.V.ValueKind == JsonValueKind.String && ClockText().IsMatch(x.V.GetString()!)))
            {
                var times = values.Select(x => (x.Row, T: x.V.GetString()![..5])).OrderBy(x => x.T, StringComparer.Ordinal).ToList();
                lines.Add($"{Label(c)}: earliest {times[0].T}{Who(times.Where(x => x.T == times[0].T).Select(x => x.Row))}, " +
                          $"latest {times[^1].T}{Who(times.Where(x => x.T == times[^1].T).Select(x => x.Row))}");
            }
            else if (values.All(x => x.V.ValueKind == JsonValueKind.String && IsoDate().IsMatch(x.V.GetString()!)))
            {
                var dates = values.Select(x => (x.Row, D: x.V.GetString()![..10])).OrderBy(x => x.D, StringComparer.Ordinal).ToList();
                if (dates[0].D == dates[^1].D) continue;
                lines.Add($"{Label(c)}: earliest {dates[0].D}{Who(dates.Where(x => x.D == dates[0].D).Select(x => x.Row))}, " +
                          $"most recent {dates[^1].D}{Who(dates.Where(x => x.D == dates[^1].D).Select(x => x.Row))}");
            }
            else if (Countable.Contains(c, StringComparer.OrdinalIgnoreCase))
            {
                var groups = values.GroupBy(x => Value(x.V, 60)).Select(g => (g.Key, Count: g.Count()))
                    .OrderByDescending(g => g.Count).ToList();
                if (groups.Count < values.Count)
                    lines.Add($"{Label(c)} count: " + string.Join(", ", groups.Take(6).Select(g => $"{g.Key} {g.Count}")) +
                              (groups.Count > 6 ? $", {groups.Count - 6} others" : ""));
            }
        }
        if (lines.Count > 0) sb.Append("Calculated: ").Append(string.Join("; ", lines)).Append('\n');
    }

    private static bool IsMinutes(string column) => column.EndsWith("Minutes", StringComparison.Ordinal) && column != "graceMinutes";

    private static string Hours(int minutes) => minutes % 60 == 0 ? $"{minutes / 60}h" : $"{minutes / 60}h {minutes % 60:00}m";

    /// <summary>A table cell: worked minutes are shown as hours ("8h 30m"), like on the page.</summary>
    private static string Cell(string column, JsonElement v, int maxLength) =>
        IsMinutes(column) && v.ValueKind == JsonValueKind.Number ? Hours(v.GetInt32()) : Value(v, maxLength);

    private static string Value(JsonElement v, int maxLength)
    {
        switch (v.ValueKind)
        {
            case JsonValueKind.Null or JsonValueKind.Undefined: return "-";
            case JsonValueKind.True: return "yes";
            case JsonValueKind.False: return "no";
            case JsonValueKind.Number: return v.ToString();
            case JsonValueKind.String:
                var s = (v.GetString() ?? "").Trim();
                if (DateTimeText().Match(s) is { Success: true } dt)
                    return dt.Groups[2].Value is "00:00" ? dt.Groups[1].Value : $"{dt.Groups[1].Value} {dt.Groups[2].Value}";
                if (ClockText().IsMatch(s)) return s[..5];
                s = Regex.Replace(s, @"\s+", " ");
                return s.Length > maxLength ? s[..maxLength] + "…" : s;
            default: return v.ToString();
        }
    }

    /// <summary>"employeeName" → "employee name".</summary>
    private static string Label(string name) => CamelSplit().Replace(name, " $1").ToLowerInvariant();

    [GeneratedRegex(@"^(\d{4}-\d{2}-\d{2})T(\d{2}:\d{2})")]
    private static partial Regex DateTimeText();

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}")]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"^\d{2}:\d{2}:\d{2}(\.\d+)?$")]
    private static partial Regex ClockText();

    [GeneratedRegex(@"(?<=[a-z])([A-Z])")]
    private static partial Regex CamelSplit();
}
