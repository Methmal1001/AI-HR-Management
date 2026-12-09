using System.Security.Claims;
using System.Text.Json;
using ClosedXML.Excel;
using HRManagement.API.Configuration;
using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Entities;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services.AI;

public sealed class AIToolRegistry : IAIToolRegistry
{
    private readonly HRDbContext _db;
    private readonly IAttendanceService _attendance;
    private readonly ILeaveService _leave;
    private readonly IHrOperationsService _operations;
    private readonly IReportService _reports;
    private readonly IAIReportStore _reportStore;
    private readonly OllamaOptions? _options;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<AIToolRegistry> _logger;

    private static readonly HashSet<string> StaffRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "System Administrator", "HR Portal Operating Officer", "HR Manager", "HR Officer"
    };

    public AIToolRegistry(
        HRDbContext db,
        IAttendanceService attendance,
        ILeaveService leave,
        IHrOperationsService operations,
        IReportService reports,
        IAIReportStore reportStore,
        Microsoft.Extensions.Options.IOptions<OllamaOptions> options,
        IHttpContextAccessor httpContextAccessor,
        ILogger<AIToolRegistry> logger)
    {
        _db = db;
        _attendance = attendance;
        _leave = leave;
        _operations = operations;
        _reports = reports;
        _reportStore = reportStore;
        _options = options.Value;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task<AIToolResult> ExecuteAsync(string toolName, JsonElement arguments, ClaimsPrincipal user, CancellationToken ct)
    {
        var fixedToolNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "GetAttendanceSummary", "GetEmployeesWithEarlyArrival", "GetLateArrivalEmployees",
            "GetMissingAttendanceRecords", "GetMyLeaveBalance", "GetLeaveApplicationStatus",
            "SearchHRPolicies", "GenerateAttendanceExcelReport", "GetDepartmentSummary"
        };
        if (!fixedToolNames.Contains(toolName))
        {
            await AuditToolAsync(user, toolName, false, "Unsupported tool", ct);
            return new AIToolResult(toolName, false, null, "This operation is not available.");
        }

        try
        {
            AIToolResult result = toolName switch
            {
                "GetAttendanceSummary" => await GetAttendanceSummaryAsync(arguments, user, ct),
                "GetEmployeesWithEarlyArrival" => await GetEarlyAsync(arguments, user, ct),
                "GetLateArrivalEmployees" => await GetLateAsync(arguments, user, ct),
                "GetMissingAttendanceRecords" => await GetMissingAsync(arguments, user, ct),
                "GetMyLeaveBalance" => await GetMyLeaveBalanceAsync(arguments, user, ct),
                "GetLeaveApplicationStatus" => await GetLeaveApplicationStatusAsync(arguments, user, ct),
                "SearchHRPolicies" => await SearchPoliciesAsync(arguments, ct),
                "GenerateAttendanceExcelReport" => await GenerateReportAsync(arguments, user, ct),
                "GetDepartmentSummary" => await GetDepartmentSummaryAsync(arguments, user, ct),
                _ => new AIToolResult(toolName, false, null, "This operation is not available.")
            };
            await AuditToolAsync(user, toolName, result.Success, result.Error, ct);
            return result;
        }
        catch (ArgumentException ex)
        {
            await AuditToolAsync(user, toolName, false, ex.Message, ct);
            return new AIToolResult(toolName, false, null, ex.Message);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Approved AI tool {Tool} failed", toolName);
            await AuditToolAsync(user, toolName, false, "Tool execution failed", ct);
            return new AIToolResult(toolName, false, null, "The requested information could not be retrieved.");
        }
    }

    private bool CanReadAttendance(ClaimsPrincipal user) =>
        user.Claims.Any(c => c.Type == ClaimTypes.Role && StaffRoles.Contains(c.Value));

    private static bool HasRole(ClaimsPrincipal user, params string[] roles) =>
        user.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).Intersect(roles).Any();

    private static int UserId(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    private static int? EmployeeId(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirst("employee_id")?.Value, out var id) ? id : null;

    private static (DateOnly Start, DateOnly End) ParseRange(JsonElement arguments)
    {
        if (!arguments.TryGetProperty("start_date", out var startElement) ||
            !arguments.TryGetProperty("end_date", out var endElement))
            throw new ArgumentException("Start date and end date are required.");
        if (!DateOnly.TryParseExact(startElement.GetString(), "yyyy-MM-dd", out var start) ||
            !DateOnly.TryParseExact(endElement.GetString(), "yyyy-MM-dd", out var end))
            throw new ArgumentException("Dates must use YYYY-MM-DD format.");
        if (start > end) throw new ArgumentException("Start date must not be after end date.");
        if (end.DayNumber - start.DayNumber > 366) throw new ArgumentException("Date range cannot exceed 366 days.");
        return (start, end);
    }

    private async Task<int?> DepartmentIdAsync(JsonElement arguments, CancellationToken ct)
    {
        if (!arguments.TryGetProperty("department", out var departmentElement)) return null;
        var name = departmentElement.GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (name.Equals("all", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("all departments", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("company", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("today", StringComparison.OrdinalIgnoreCase))
            return null;
        var department = await _db.Departments.AsNoTracking().FirstOrDefaultAsync(d =>
            d.Name.Contains(name) || d.Code.Contains(name), ct);
        if (department is not null) return department.Id;
        var normalized = name.Replace(" department", "", StringComparison.OrdinalIgnoreCase).Trim();
        department = await _db.Departments.AsNoTracking().FirstOrDefaultAsync(d =>
            d.Name.Contains(normalized) || d.Code.Contains(normalized) ||
            normalized.Contains(d.Code) || normalized.Contains(d.Name), ct);
        return department?.Id;
    }

    private async Task<AIToolResult> GetAttendanceSummaryAsync(JsonElement arguments, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!CanReadAttendance(user)) return Unauthorized(user, "GetAttendanceSummary");
        var (start, end) = ParseRange(arguments);
        var departmentId = await DepartmentIdAsync(arguments, ct);
        var summary = await _attendance.GetSummaryAsync(new AttendanceQuery
        {
            From = start,
            To = end,
            DepartmentId = departmentId,
            PageSize = 100
        }, ct);
        return new AIToolResult("GetAttendanceSummary", true, summary, null);
    }

    private async Task<AIToolResult> GetEarlyAsync(JsonElement arguments, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!CanReadAttendance(user)) return Unauthorized(user, "GetEmployeesWithEarlyArrival");
        var (start, end) = ParseRange(arguments);
        var departmentId = await DepartmentIdAsync(arguments, ct);
        var cutoff = new TimeOnly(9, 0);
        var query = _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.AttendanceDate >= start && a.AttendanceDate <= end &&
                        a.InTime != null && a.InTime.Value < cutoff);
        if (departmentId is { } id) query = query.Where(a => a.Employee.DepartmentId == id);
        if (arguments.TryGetProperty("employee", out var employeeElement))
        {
            var term = employeeElement.GetString()?.Trim();
            if (!string.IsNullOrWhiteSpace(term))
                query = query.Where(a => a.Employee.EmployeeCode.Contains(term) ||
                                         a.Employee.FirstName.Contains(term) || a.Employee.LastName.Contains(term));
        }

        var max = Math.Clamp(_options?.MaxRecordCount ?? 100, 1, 100);
        var rows = await query.OrderBy(a => a.AttendanceDate).ThenBy(a => a.InTime)
            .Take(max).Select(a => new
            {
                a.AttendanceDate,
                EmployeeCode = a.Employee.EmployeeCode,
                EmployeeName = a.Employee.FirstName + " " + a.Employee.LastName,
                Department = a.Employee.Department.Name,
                InTime = a.InTime,
                Shift = a.Shift.Name,
                ShiftStartTime = a.Shift.StartTime
            }).ToListAsync(ct);
        return new AIToolResult("GetEmployeesWithEarlyArrival", true, new
        {
            start,
            end,
            cutoff = "09:00",
            count = rows.Count,
            limited = rows.Count == max,
            records = rows
        }, null);
    }

    private async Task<AIToolResult> GetLateAsync(JsonElement arguments, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!CanReadAttendance(user)) return Unauthorized(user, "GetLateArrivalEmployees");
        var (start, end) = ParseRange(arguments);
        var departmentId = await DepartmentIdAsync(arguments, ct);
        var query = _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.AttendanceDate >= start && a.AttendanceDate <= end &&
                        a.AttendanceStatus.Code == "LATE");
        if (departmentId is { } id) query = query.Where(a => a.Employee.DepartmentId == id);
        var max = Math.Clamp(_options?.MaxRecordCount ?? 100, 1, 100);
        var rows = await query.OrderBy(a => a.AttendanceDate).ThenBy(a => a.Employee.EmployeeCode).Take(max)
            .Select(a => new
            {
                a.AttendanceDate,
                EmployeeCode = a.Employee.EmployeeCode,
                EmployeeName = a.Employee.FirstName + " " + a.Employee.LastName,
                Department = a.Employee.Department.Name,
                InTime = a.InTime,
                ShiftStartTime = a.Shift.StartTime,
                GraceMinutes = a.Shift.GraceMinutes
            }).ToListAsync(ct);
        return new AIToolResult("GetLateArrivalEmployees", true, new
        {
            start,
            end,
            count = rows.Count,
            limited = rows.Count == max,
            records = rows
        }, null);
    }

    private async Task<AIToolResult> GetMissingAsync(JsonElement arguments, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!CanReadAttendance(user)) return Unauthorized(user, "GetMissingAttendanceRecords");
        var (start, end) = ParseRange(arguments);
        var departmentId = await DepartmentIdAsync(arguments, ct);
        var query = _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.AttendanceDate >= start && a.AttendanceDate <= end &&
                        (a.InTime == null || a.OutTime == null ||
                         a.AttendanceStatus.Code == "MISSING_IN" || a.AttendanceStatus.Code == "MISSING_OUT"));
        if (departmentId is { } id) query = query.Where(a => a.Employee.DepartmentId == id);
        var max = Math.Clamp(_options?.MaxRecordCount ?? 100, 1, 100);
        var rows = await query.OrderBy(a => a.AttendanceDate).Take(max).Select(a => new
        {
            a.AttendanceDate,
            EmployeeCode = a.Employee.EmployeeCode,
            EmployeeName = a.Employee.FirstName + " " + a.Employee.LastName,
            Department = a.Employee.Department.Name,
            InTime = a.InTime,
            OutTime = a.OutTime,
            Status = a.AttendanceStatus.Name
        }).ToListAsync(ct);
        return new AIToolResult("GetMissingAttendanceRecords", true, new
        {
            start,
            end,
            count = rows.Count,
            limited = rows.Count == max,
            records = rows
        }, null);
    }

    private async Task<AIToolResult> GetMyLeaveBalanceAsync(JsonElement arguments, ClaimsPrincipal user, CancellationToken ct)
    {
        var employeeId = EmployeeId(user);
        if (employeeId is null) return new AIToolResult("GetMyLeaveBalance", false, null, "No employee identity is linked to this account.");
        var year = arguments.TryGetProperty("year", out var yearElement) && yearElement.TryGetInt32(out var suppliedYear)
            ? suppliedYear
            : SriLankaTime.Today.Year;
        if (year < 2000 || year > 2100) throw new ArgumentException("Leave year is invalid.");
        var balances = await _db.LeaveBalances.AsNoTracking()
            .Where(b => b.EmployeeId == employeeId && b.Year == year)
            .Select(b => new
            {
                b.LeaveType.Name,
                b.EntitledDays,
                b.UsedDays,
                RemainingDays = b.EntitledDays - b.UsedDays
            }).ToListAsync(ct);
        return new AIToolResult("GetMyLeaveBalance", true, new { year, balances }, null);
    }

    private async Task<AIToolResult> GetLeaveApplicationStatusAsync(JsonElement arguments, ClaimsPrincipal user, CancellationToken ct)
    {
        var employeeId = EmployeeId(user);
        var canViewAll = HasRole(user, "System Administrator", "HR Portal Operating Officer", "HR Manager", "HR Officer");
        if (employeeId is null && !canViewAll)
            return new AIToolResult("GetLeaveApplicationStatus", false, null, "No authorized leave applications are available.");

        var query = _db.LeaveApplications.AsNoTracking();
        if (!canViewAll) query = query.Where(a => a.EmployeeId == employeeId);
        if (arguments.TryGetProperty("status", out var statusElement))
        {
            var status = statusElement.GetString();
            if (!string.IsNullOrWhiteSpace(status)) query = query.Where(a => a.Status == status);
        }
        var rows = await query.OrderByDescending(a => a.AppliedAt).Take(100).Select(a => new
        {
            a.Id,
            EmployeeCode = canViewAll ? a.Employee.EmployeeCode : null,
            EmployeeName = canViewAll ? a.Employee.FirstName + " " + a.Employee.LastName : null,
            LeaveType = a.LeaveType.Name,
            a.StartDate,
            a.EndDate,
            a.TotalDays,
            a.Status,
            a.AppliedAt,
            a.DecidedAt
        }).ToListAsync(ct);
        return new AIToolResult("GetLeaveApplicationStatus", true, new { count = rows.Count, applications = rows }, null);
    }

    private async Task<AIToolResult> SearchPoliciesAsync(JsonElement arguments, CancellationToken ct)
    {
        var term = arguments.TryGetProperty("search", out var searchElement) ? searchElement.GetString()?.Trim() : null;
        if (string.IsNullOrWhiteSpace(term)) throw new ArgumentException("A policy search term is required.");
        if (term.Length > 100) throw new ArgumentException("The policy search term is too long.");
        // Every keyword must appear (in any order) in the title, code or text: "leave annual" still finds "Annual Leave".
        string[] ignored = ["policy", "policies", "the", "and", "for", "what", "about", "find", "show", "company"];
        var words = term.Split([' ', ',', '.', '?', '!', '"', '\''], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2 && !ignored.Contains(w, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToList();
        if (words.Count == 0) words = [term];

        var matching = _db.HRPolicies.AsNoTracking();
        foreach (var word in words)
            matching = matching.Where(p => p.Title.Contains(word) || p.PolicyCode.Contains(word) || p.Content.Contains(word));

        var rows = await matching.Where(p => p.ApprovalStatus == "Approved")
            .OrderByDescending(p => p.Title.Contains(words[0])).ThenBy(p => p.PolicyCode).Take(20)
            .Select(p => new
            {
                p.Id,
                p.PolicyCode,
                p.Title,
                p.Category.Name,
                p.Content,
                p.CurrentVersion,
                p.EffectiveDate,
                p.ApprovalStatus,
                p.SourceDocument,
                p.IsSample
            }).ToListAsync(ct);
        // Unapproved policies are never quoted; only their titles and status are reported, so users know they exist.
        object unapproved = Array.Empty<object>();
        if (rows.Count == 0)
            unapproved = await matching.Where(p => p.ApprovalStatus != "Approved")
                .OrderByDescending(p => p.Title.Contains(words[0])).ThenBy(p => p.PolicyCode).Take(5)
                .Select(p => new { p.PolicyCode, p.Title, p.ApprovalStatus }).ToListAsync(ct);
        return new AIToolResult("SearchHRPolicies", true, new
        {
            search = term,
            count = rows.Count,
            policies = rows,
            unapproved
        }, null);
    }

    private async Task<AIToolResult> GenerateReportAsync(JsonElement arguments, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!CanReadAttendance(user)) return Unauthorized(user, "GenerateAttendanceExcelReport");
        var (start, end) = ParseRange(arguments);
        var departmentId = await DepartmentIdAsync(arguments, ct);

        var query = _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.AttendanceDate >= start && a.AttendanceDate <= end &&
                        a.InTime != null && a.InTime.Value < new TimeOnly(9, 0));
        if (departmentId is { } id) query = query.Where(a => a.Employee.DepartmentId == id);

        var rows = await query.OrderBy(a => a.AttendanceDate).ThenBy(a => a.Employee.EmployeeCode).Select(a => new
        {
            Date = a.AttendanceDate,
            Code = a.Employee.EmployeeCode,
            Name = a.Employee.FirstName + " " + a.Employee.LastName,
            Department = a.Employee.Department.Name,
            InTime = a.InTime,
            Shift = a.Shift.Name,
            Source = a.Source
        }).Take(10000).ToListAsync(ct);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Early Arrivals");
        sheet.Cell(1, 1).Value = "Date";
        sheet.Cell(1, 2).Value = "Employee Code";
        sheet.Cell(1, 3).Value = "Employee Name";
        sheet.Cell(1, 4).Value = "Department";
        sheet.Cell(1, 5).Value = "In Time";
        sheet.Cell(1, 6).Value = "Shift";
        sheet.Cell(1, 7).Value = "Source";
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            sheet.Cell(i + 2, 1).Value = row.Date.ToString("yyyy-MM-dd");
            sheet.Cell(i + 2, 2).Value = row.Code;
            sheet.Cell(i + 2, 3).Value = row.Name;
            sheet.Cell(i + 2, 4).Value = row.Department;
            sheet.Cell(i + 2, 5).Value = row.InTime?.ToString("HH:mm") ?? "";
            sheet.Cell(i + 2, 6).Value = row.Shift;
            sheet.Cell(i + 2, 7).Value = row.Source;
        }
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        var fileName = $"early-arrivals-{start:yyyyMMdd}-{end:yyyyMMdd}.xlsx";
        var reportId = _reportStore.Save(UserId(user), fileName, stream.ToArray());
        return new AIToolResult("GenerateAttendanceExcelReport", true, new
        {
            reportId,
            fileName,
            downloadUrl = $"/api/ai/reports/{reportId}",
            recordCount = rows.Count
        }, null);
    }

    private async Task<AIToolResult> GetDepartmentSummaryAsync(JsonElement arguments, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!CanReadAttendance(user)) return Unauthorized(user, "GetDepartmentSummary");
        var (start, end) = ParseRange(arguments);
        var departmentId = await DepartmentIdAsync(arguments, ct);
        var departmentName = departmentId is null
            ? null
            : await _db.Departments.Where(d => d.Id == departmentId).Select(d => d.Name).FirstAsync(ct);

        var report = await _reports.GetMonthlyAttendanceAsync(start.Year, start.Month, ct);
        var rows = departmentName is null
            ? report.Rows
            : report.Rows.Where(r => r.Department.Equals(departmentName, StringComparison.OrdinalIgnoreCase)).ToList();
        return new AIToolResult("GetDepartmentSummary", true, new
        {
            start,
            end,
            departments = rows
        }, null);
    }

    private AIToolResult Unauthorized(ClaimsPrincipal user, string toolName)
    {
        _logger.LogWarning("User {UserId} was denied AI tool {Tool}", UserId(user), toolName);
        return new AIToolResult(toolName, false, null, "You are not authorized to use this operation.");
    }

    private async Task AuditToolAsync(ClaimsPrincipal user, string toolName, bool success, string? error, CancellationToken ct)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = UserId(user) > 0 ? UserId(user) : null,
            Action = success ? "AI_TOOL_SUCCESS" : "AI_TOOL_DENIED",
            EntityName = "AI",
            EntityId = toolName,
            Details = error,
            IpAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            Timestamp = SriLankaTime.Now
        });
        await _db.SaveChangesAsync(ct);
    }
}
