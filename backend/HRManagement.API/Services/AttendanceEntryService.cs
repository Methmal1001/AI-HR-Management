using HRManagement.API.Configuration;
using HRManagement.API.Data;
using HRManagement.API.DTOs;
using HRManagement.API.Entities;
using HRManagement.API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services;

/// <summary>
/// Manual attendance entries. The same rules are used for the preview shown to the user and for the save,
/// so what is confirmed is exactly what is stored.
/// </summary>
public sealed class AttendanceEntryService : IAttendanceEntryService
{
    private const int HalfDayMinutes = 4 * 60;
    private readonly HRDbContext _db;

    public AttendanceEntryService(HRDbContext db) => _db = db;

    public async Task<AttendancePreviewDto> PreviewAsync(CreateAttendanceRequest request, CancellationToken ct)
    {
        var errors = new List<string>();
        var today = SriLankaTime.Today;
        var remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();

        if (request.AttendanceDate > today) errors.Add("The date is in the future.");
        if (request.AttendanceDate < today.AddDays(-90)) errors.Add("Entries older than 90 days must be corrected by an administrator.");
        if (request.InTime is null && request.OutTime is null) errors.Add("Give at least a clock-in or a clock-out time.");
        if (request.InTime is { } i && request.OutTime is { } o && o <= i) errors.Add("The clock-out time must be after the clock-in time.");

        var (employee, employeeError) = await FindEmployeeAsync(request.Employee, ct);
        if (employeeError is not null) errors.Add(employeeError);
        if (employee is null)
            return new AttendancePreviewDto(null, request.AttendanceDate, request.InTime, request.OutTime, 0, null, null, null, null, remarks, errors);

        var existing = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.EmployeeId == employee.Id && a.AttendanceDate == request.AttendanceDate)
            .Select(a => new { a.InTime, a.OutTime }).FirstOrDefaultAsync(ct);
        if (existing is not null)
            errors.Add($"{employee.FirstName} {employee.LastName} already has an attendance record on {request.AttendanceDate:d MMM yyyy} " +
                       $"(in {existing.InTime?.ToString("HH:mm") ?? "—"}, out {existing.OutTime?.ToString("HH:mm") ?? "—"}). Changing an existing record is not supported yet.");

        var shift = employee.Shift;
        var (statusCode, workMinutes) = Classify(request.AttendanceDate, request.InTime, request.OutTime, shift);
        var status = await _db.AttendanceStatuses.AsNoTracking().Where(s => s.Code == statusCode).Select(s => s.Name).FirstAsync(ct);
        var reference = new EmployeeRefDto(employee.Id, employee.EmployeeCode, $"{employee.FirstName} {employee.LastName}", employee.Department.Name);

        return new AttendancePreviewDto(reference, request.AttendanceDate, request.InTime, request.OutTime, shift.BreakMinutes,
            workMinutes, statusCode, status, shift.Name, remarks, errors);
    }

    public async Task<(AttendanceRecordDto? Record, AttendancePreviewDto Preview)> CreateAsync(
        CreateAttendanceRequest request, int? userId, string channel, CancellationToken ct)
    {
        var preview = await PreviewAsync(request, ct);
        if (preview.Errors.Count > 0 || preview.Employee is null) return (null, preview);

        var now = SriLankaTime.Now;
        var statusId = await _db.AttendanceStatuses.Where(s => s.Code == preview.StatusCode).Select(s => s.Id).FirstAsync(ct);
        var shiftId = await _db.Employees.Where(e => e.Id == preview.Employee.Id).Select(e => e.ShiftId).FirstAsync(ct);
        var record = new AttendanceRecord
        {
            EmployeeId = preview.Employee.Id,
            AttendanceDate = preview.AttendanceDate,
            InTime = preview.InTime,
            OutTime = preview.OutTime,
            BreakMinutes = preview.BreakMinutes,
            WorkMinutes = preview.WorkMinutes,
            AttendanceStatusId = statusId,
            ShiftId = shiftId,
            Source = "Manual",
            IsSuspicious = false,
            Remarks = preview.Remarks is null ? $"Manual entry ({channel})" : $"{preview.Remarks} ({channel})",
            CreatedAt = now,
            UpdatedAt = now,
        };
        _db.AttendanceRecords.Add(record);
        await _db.SaveChangesAsync(ct);

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = "ATTENDANCE_MANUAL_ENTRY",
            EntityName = "AttendanceRecord",
            EntityId = record.Id.ToString(),
            Details = $"{preview.Employee.Code} {preview.AttendanceDate:yyyy-MM-dd} in {preview.InTime?.ToString("HH:mm") ?? "-"} " +
                      $"out {preview.OutTime?.ToString("HH:mm") ?? "-"} ({preview.StatusCode}) via {channel}",
            Timestamp = now,
        });
        await _db.SaveChangesAsync(ct);

        var dto = new AttendanceRecordDto(record.Id, record.AttendanceDate, preview.Employee, record.InTime, record.OutTime,
            record.BreakMinutes, record.WorkMinutes, preview.StatusCode!, preview.Status!, preview.Shift!, record.Source,
            record.IsSuspicious, record.Remarks);
        return (dto, preview);
    }

    /// <summary>Same status rules as the attendance data: weekend, missing punch, late after shift start + grace, half day.</summary>
    private static (string Code, int? WorkMinutes) Classify(DateOnly date, TimeOnly? inTime, TimeOnly? outTime, Shift shift)
    {
        int? work = inTime is { } i && outTime is { } o ? Math.Max(0, (int)(o - i).TotalMinutes - shift.BreakMinutes) : null;
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return ("WEEKEND", work);
        if (inTime is null) return ("MISSING_IN", work);
        if (outTime is null) return ("MISSING_OUT", work);
        if (work < HalfDayMinutes) return ("HALF_DAY", work);
        return inTime.Value > shift.StartTime.AddMinutes(shift.GraceMinutes) ? ("LATE", work) : ("PRESENT", work);
    }

    /// <summary>Employee code, or a name that matches exactly one employee.</summary>
    private async Task<(Employee? Employee, string? Error)> FindEmployeeAsync(string text, CancellationToken ct)
    {
        var term = text.Trim();
        var employees = _db.Employees.Include(e => e.Shift).Include(e => e.Department);

        var byCode = await employees.FirstOrDefaultAsync(e => e.EmployeeCode == term, ct);
        if (byCode is not null) return (byCode, null);

        var matches = await employees
            .Where(e => (e.FirstName + " " + e.LastName).Contains(term) || e.FirstName == term || e.LastName == term)
            .OrderBy(e => e.EmployeeCode).Take(6).ToListAsync(ct);
        return matches.Count switch
        {
            0 => (null, $"I couldn't find an employee called \"{term}\". Please use the employee code, for example EMP0012."),
            1 => (matches[0], null),
            _ => (null, $"Several employees match \"{term}\": " +
                        string.Join(", ", matches.Take(5).Select(e => $"{e.FirstName} {e.LastName} ({e.EmployeeCode})")) +
                        ". Please use the employee code."),
        };
    }
}
