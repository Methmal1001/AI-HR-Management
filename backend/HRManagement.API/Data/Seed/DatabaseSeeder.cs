using HRManagement.API.Configuration;
using HRManagement.API.Entities;
using Microsoft.EntityFrameworkCore;
using static HRManagement.API.Data.Seed.SeedReferenceData;

namespace HRManagement.API.Data.Seed;

/// <summary>
/// Idempotent, deterministic sample-data seeder.
/// <para>
/// Re-running is safe: reference data is matched by natural key (codes / names / dates) and only
/// missing rows are inserted; transactional data (attendance, leave applications, reviews, …) is
/// only generated when none exists yet for the sample period. Random values come from fixed seeds,
/// so every run produces the same data.
/// </para>
/// All data is fictional.
/// </summary>
public sealed partial class DatabaseSeeder
{
    public static readonly DateOnly SampleStart = new(2026, 9, 1);
    public static readonly DateOnly SampleEnd = new(2026, 12, 7);
    private const int BaseSeed = 20261208;

    /// <summary>Employees who are deliberately generated with frequent late arrivals.</summary>
    private static readonly HashSet<string> HabituallyLate = new() { "EMP0012", "EMP0019", "EMP0027", "EMP0033", "EMP0041" };

    private readonly HRDbContext _db;
    private readonly ILogger<DatabaseSeeder> _logger;
    private readonly IConfiguration _config;
    private readonly DateTimeOffset _seedTimestamp = new(2026, 8, 31, 8, 0, 0, SriLankaTime.Offset);

    public DatabaseSeeder(HRDbContext db, ILogger<DatabaseSeeder> logger, IConfiguration config)
    {
        _db = db;
        _logger = logger;
        _config = config;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedRolesAsync(ct);
        await SeedAttendanceStatusesAsync(ct);
        await SeedShiftsAsync(ct);
        await SeedDepartmentsAndDesignationsAsync(ct);
        await SeedLeaveTypesAsync(ct);
        await SeedHolidaysAsync(ct);
        await SeedEmployeesAsync(ct);
        await SeedLeaveApplicationsAsync(ct);
        await SeedLeaveBalancesAsync(ct);
        await SeedAttendanceAsync(ct);
        await SeedPayrollAsync(ct);
        await SeedPoliciesAsync(ct);
        await SeedPerformanceReviewsAsync(ct);
        await SeedTrainingRecordsAsync(ct);
        await SeedEmployeeDocumentsAsync(ct);
        await SeedDisciplinaryRecordsAsync(ct);
        await SeedSystemSettingsAsync(ct);
        await SeedUsersAsync(ct);
        await SeedAuditLogsAsync(ct);
        _logger.LogInformation("Database seeding finished.");
    }

    // ------------------------------------------------------------------ reference data

    private async Task SeedRolesAsync(CancellationToken ct)
    {
        var existing = await _db.Roles.Select(r => r.Name).ToListAsync(ct);
        foreach (var (name, description) in Roles.Where(r => !existing.Contains(r.Name)))
            _db.Roles.Add(new Role { Name = name, Description = description, CreatedAt = _seedTimestamp, UpdatedAt = _seedTimestamp });
        await SaveAsync("Roles", ct);
    }

    private async Task SeedAttendanceStatusesAsync(CancellationToken ct)
    {
        var existing = await _db.AttendanceStatuses.Select(s => s.Code).ToListAsync(ct);
        foreach (var (code, name, description) in AttendanceStatuses.Where(s => !existing.Contains(s.Code)))
            _db.AttendanceStatuses.Add(new AttendanceStatus { Code = code, Name = name, Description = description });
        await SaveAsync("AttendanceStatuses", ct);
    }

    private async Task SeedShiftsAsync(CancellationToken ct)
    {
        var existing = await _db.Shifts.Select(s => s.Name).ToListAsync(ct);
        foreach (var s in Shifts.Where(s => !existing.Contains(s.Name)))
            _db.Shifts.Add(new Shift
            {
                Name = s.Name, StartTime = s.Start, EndTime = s.End, BreakMinutes = s.Break, GraceMinutes = s.Grace,
                CreatedAt = _seedTimestamp, UpdatedAt = _seedTimestamp,
            });
        await SaveAsync("Shifts", ct);
    }

    private async Task SeedDepartmentsAndDesignationsAsync(CancellationToken ct)
    {
        var departments = await _db.Departments.Include(d => d.Designations).ToListAsync(ct);
        foreach (var d in Departments)
        {
            var dept = departments.FirstOrDefault(x => x.Code == d.Code);
            if (dept is null)
            {
                dept = new Department { Code = d.Code, Name = d.Name, Description = $"{d.Name} department (sample).", CreatedAt = _seedTimestamp, UpdatedAt = _seedTimestamp };
                _db.Departments.Add(dept);
            }

            foreach (var (title, grade) in d.Designations)
            {
                if (dept.Designations.All(x => x.Title != title))
                    dept.Designations.Add(new Designation { Title = title, Grade = grade, CreatedAt = _seedTimestamp, UpdatedAt = _seedTimestamp });
            }
        }
        await SaveAsync("Departments/Designations", ct);
    }

    private async Task SeedLeaveTypesAsync(CancellationToken ct)
    {
        var existing = await _db.LeaveTypes.Select(t => t.Code).ToListAsync(ct);
        foreach (var t in LeaveTypes.Where(t => !existing.Contains(t.Code)))
            _db.LeaveTypes.Add(new LeaveType
            {
                Code = t.Code, Name = t.Name, AnnualEntitlementDays = t.Days, IsPaid = t.Paid, RequiresDocument = t.Doc,
                CreatedAt = _seedTimestamp, UpdatedAt = _seedTimestamp,
            });
        await SaveAsync("LeaveTypes", ct);
    }

    private async Task SeedHolidaysAsync(CancellationToken ct)
    {
        var existing = await _db.Holidays.Select(h => h.HolidayDate).ToListAsync(ct);
        foreach (var h in Holidays.Where(h => !existing.Contains(h.Date)))
            _db.Holidays.Add(new Holiday
            {
                HolidayDate = h.Date, Name = h.Name, HolidayType = h.Type, Description = h.Note,
                CreatedAt = _seedTimestamp, UpdatedAt = _seedTimestamp,
            });
        await SaveAsync("Holidays", ct);
    }

    // ------------------------------------------------------------------ employees

    private async Task SeedEmployeesAsync(CancellationToken ct)
    {
        var departments = await _db.Departments.Include(d => d.Designations).ToDictionaryAsync(d => d.Code, ct);
        var shifts = await _db.Shifts.ToDictionaryAsync(s => s.Name, ct);
        var existingCodes = (await _db.Employees.Select(e => e.EmployeeCode).ToListAsync(ct)).ToHashSet();

        var rng = new Random(BaseSeed);
        var index = 0;
        var plan = new List<(string Code, string DeptCode, bool IsHead)>();

        foreach (var d in Departments)
        {
            var dept = departments[d.Code];
            var designations = d.Designations.Select(x => dept.Designations.Single(y => y.Title == x.Title)).ToList();

            for (var i = 0; i < d.Headcount; i++)
            {
                index++;
                var code = $"EMP{index:0000}";
                var isHead = i == 0;
                plan.Add((code, d.Code, isHead));

                // Always draw the random numbers, even for existing rows, so the sequence stays deterministic.
                var designation = isHead ? designations[0] : designations[1 + (i - 1) % Math.Max(1, designations.Count - 1)];
                var grade = designation.Grade ?? "E1";
                var first = FirstNames[index - 1];
                var last = LastNames[(index * 7) % LastNames.Length];
                var dob = new DateOnly(1970 + rng.Next(0, 33), rng.Next(1, 13), rng.Next(1, 29));
                var joined = grade.StartsWith('M')
                    ? new DateOnly(2014 + rng.Next(0, 6), rng.Next(1, 13), rng.Next(1, 29))
                    : new DateOnly(2016 + rng.Next(0, 10), rng.Next(1, 13), rng.Next(1, 29));
                if (joined > new DateOnly(2026, 6, 30)) joined = new DateOnly(2026, 6, 1);
                var salary = grade switch
                {
                    "M1" => 750_000m,
                    "M2" => 350_000m + rng.Next(0, 31) * 5_000m,
                    "S1" => 200_000m + rng.Next(0, 21) * 5_000m,
                    "E1" => 90_000m + rng.Next(0, 19) * 5_000m,
                    _ => 60_000m + rng.Next(0, 5) * 5_000m,
                };
                var phone = $"+94 7{rng.Next(0, 9)} {rng.Next(100, 1000)} {rng.Next(1000, 10000)}";
                var address = $"No. {rng.Next(1, 250)}, {Streets[rng.Next(Streets.Length)]}, {Towns[rng.Next(Towns.Length)]}";
                var location = d.Code switch
                {
                    "OPS" when i >= 5 => "Kandy Branch",
                    "SAL" when i >= 6 => "Galle Branch",
                    _ => "Head Office - Colombo 03",
                };
                var shift = d.Code == "OPS" && i is >= 1 and <= 3 ? shifts["Early Day"] : shifts["Standard Day"];
                var employmentType = joined.Year >= 2026 ? "Probation" : (grade == "A1" || rng.NextDouble() < 0.1 ? "Contract" : "Permanent");

                if (existingCodes.Contains(code)) continue;

                _db.Employees.Add(new Employee
                {
                    EmployeeCode = code,
                    FirstName = first,
                    LastName = last,
                    Email = $"{first}.{last.Replace(" ", string.Empty)}@sample-hr.test".ToLowerInvariant(),
                    PhoneNumber = phone,
                    Address = address,
                    DateOfBirth = dob,
                    DateOfJoining = joined,
                    DepartmentId = dept.Id,
                    DesignationId = designation.Id,
                    EmploymentType = employmentType,
                    EmploymentStatus = "Active",
                    WorkLocation = location,
                    ShiftId = shift.Id,
                    BasicSalary = salary,
                    CreatedAt = _seedTimestamp,
                    UpdatedAt = _seedTimestamp,
                });
            }
        }
        await SaveAsync("Employees", ct);

        // Reporting lines: GM → department heads → staff. Re-applying is idempotent.
        var employees = await _db.Employees.ToDictionaryAsync(e => e.EmployeeCode, ct);
        var gm = employees[plan.First(p => p.DeptCode == "MGT").Code];
        foreach (var group in plan.GroupBy(p => p.DeptCode))
        {
            var head = employees[group.First(p => p.IsHead).Code];
            if (head.Id != gm.Id && head.ReportingManagerId is null) head.ReportingManagerId = gm.Id;
            foreach (var p in group.Where(p => !p.IsHead))
            {
                var e = employees[p.Code];
                if (e.ReportingManagerId is null) e.ReportingManagerId = head.Id;
            }
        }
        await SaveAsync("Employee reporting lines", ct);
    }

    // ------------------------------------------------------------------ leave

    private async Task SeedLeaveApplicationsAsync(CancellationToken ct)
    {
        if (await _db.LeaveApplications.AnyAsync(ct))
        {
            _logger.LogInformation("LeaveApplications already present — skipped.");
            return;
        }

        var employees = await _db.Employees.OrderBy(e => e.EmployeeCode).ToListAsync(ct);
        var leaveTypes = await _db.LeaveTypes.ToDictionaryAsync(t => t.Code, ct);
        var holidays = (await _db.Holidays.Select(h => h.HolidayDate).ToListAsync(ct)).ToHashSet();
        var rng = new Random(BaseSeed + 1);
        var workingDays = EachDay(SampleStart, SampleEnd).Where(d => IsWorkingDay(d, holidays)).ToList();
        var futureDays = EachDay(new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 31)).Where(d => IsWorkingDay(d, holidays)).ToList();
        var typeCodes = new[] { "ANNUAL", "ANNUAL", "CASUAL", "MEDICAL" };

        foreach (var emp in employees)
        {
            var taken = new HashSet<DateOnly>();
            var approvedCount = rng.Next(1, 4);
            for (var n = 0; n < approvedCount; n++)
            {
                var days = PickConsecutiveWorkingDays(workingDays, rng.Next(1, 4), taken, rng);
                if (days.Count == 0) continue;
                var type = leaveTypes[typeCodes[rng.Next(typeCodes.Length)]];
                var applied = SriLankaTime.At(days[0].AddDays(-rng.Next(3, 15)), new TimeOnly(10, rng.Next(0, 60)));
                _db.LeaveApplications.Add(new LeaveApplication
                {
                    EmployeeId = emp.Id,
                    LeaveTypeId = type.Id,
                    StartDate = days[0],
                    EndDate = days[^1],
                    TotalDays = days.Count,
                    Reason = $"{type.Name} (sample request)",
                    Status = "Approved",
                    ApprovedById = emp.ReportingManagerId,
                    AppliedAt = applied,
                    DecidedAt = applied.AddHours(rng.Next(2, 48)),
                    CreatedAt = applied,
                    UpdatedAt = applied,
                });
            }

            var extra = rng.NextDouble();
            if (extra < 0.25)
            {
                // Pending future leave.
                var days = PickConsecutiveWorkingDays(futureDays, rng.Next(1, 3), new HashSet<DateOnly>(), rng);
                if (days.Count == 0) continue;
                var applied = new DateTimeOffset(2026, 12, rng.Next(1, 8), 11, 0, 0, SriLankaTime.Offset);
                _db.LeaveApplications.Add(new LeaveApplication
                {
                    EmployeeId = emp.Id, LeaveTypeId = leaveTypes["ANNUAL"].Id, StartDate = days[0], EndDate = days[^1],
                    TotalDays = days.Count, Reason = "Annual Leave (sample request)", Status = "Pending",
                    AppliedAt = applied, CreatedAt = applied, UpdatedAt = applied,
                });
            }
            else if (extra < 0.35)
            {
                // Rejected request (does not affect attendance).
                var days = PickConsecutiveWorkingDays(workingDays, 1, new HashSet<DateOnly>(taken), rng);
                if (days.Count == 0) continue;
                var applied = SriLankaTime.At(days[0].AddDays(-5), new TimeOnly(9, 30));
                _db.LeaveApplications.Add(new LeaveApplication
                {
                    EmployeeId = emp.Id, LeaveTypeId = leaveTypes["CASUAL"].Id, StartDate = days[0], EndDate = days[0],
                    TotalDays = 1, Reason = "Casual Leave (sample request)", Status = "Rejected",
                    ApprovedById = emp.ReportingManagerId, AppliedAt = applied, DecidedAt = applied.AddDays(1),
                    CreatedAt = applied, UpdatedAt = applied.AddDays(1),
                });
            }
        }
        await SaveAsync("LeaveApplications", ct);
    }

    private async Task SeedLeaveBalancesAsync(CancellationToken ct)
    {
        const int year = 2026;
        var employees = await _db.Employees.Select(e => e.Id).ToListAsync(ct);
        var leaveTypes = await _db.LeaveTypes.Where(t => t.Code == "ANNUAL" || t.Code == "CASUAL" || t.Code == "MEDICAL").ToListAsync(ct);
        var existing = (await _db.LeaveBalances.Where(b => b.Year == year)
            .Select(b => new { b.EmployeeId, b.LeaveTypeId }).ToListAsync(ct))
            .Select(x => (x.EmployeeId, x.LeaveTypeId)).ToHashSet();
        var used = await _db.LeaveApplications
            .Where(a => a.Status == "Approved" && a.StartDate.Year == year)
            .GroupBy(a => new { a.EmployeeId, a.LeaveTypeId })
            .Select(g => new { g.Key.EmployeeId, g.Key.LeaveTypeId, Days = g.Sum(a => a.TotalDays) })
            .ToListAsync(ct);

        foreach (var empId in employees)
        foreach (var type in leaveTypes)
        {
            if (existing.Contains((empId, type.Id))) continue;
            _db.LeaveBalances.Add(new LeaveBalance
            {
                EmployeeId = empId,
                LeaveTypeId = type.Id,
                Year = year,
                EntitledDays = type.AnnualEntitlementDays,
                UsedDays = used.FirstOrDefault(u => u.EmployeeId == empId && u.LeaveTypeId == type.Id)?.Days ?? 0m,
                CreatedAt = _seedTimestamp,
                UpdatedAt = SriLankaTime.At(SampleEnd, new TimeOnly(18, 0)),
            });
        }
        await SaveAsync("LeaveBalances", ct);
    }

    // ------------------------------------------------------------------ attendance

    private async Task SeedAttendanceAsync(CancellationToken ct)
    {
        if (await _db.AttendanceRecords.AnyAsync(a => a.AttendanceDate >= SampleStart && a.AttendanceDate <= SampleEnd, ct))
        {
            _logger.LogInformation("AttendanceRecords already present for {Start}–{End} — skipped.", SampleStart, SampleEnd);
            return;
        }

        var employees = await _db.Employees.Include(e => e.Shift).OrderBy(e => e.EmployeeCode).ToListAsync(ct);
        var status = await _db.AttendanceStatuses.ToDictionaryAsync(s => s.Code, s => s.Id, ct);
        var holidays = await _db.Holidays.ToDictionaryAsync(h => h.HolidayDate, h => h.Name, ct);
        var leaves = await _db.LeaveApplications.Include(l => l.LeaveType)
            .Where(l => l.Status == "Approved").ToListAsync(ct);
        var leaveByEmpDate = new Dictionary<(int, DateOnly), string>();
        foreach (var l in leaves)
            foreach (var d in EachDay(l.StartDate, l.EndDate))
                leaveByEmpDate[(l.EmployeeId, d)] = l.LeaveType.Name;

        var rng = new Random(BaseSeed + 2);
        var records = new List<AttendanceRecord>();

        foreach (var date in EachDay(SampleStart, SampleEnd))
        {
            var weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            holidays.TryGetValue(date, out var holidayName);

            foreach (var emp in employees)
            {
                if (date < emp.DateOfJoining) continue;
                var shift = emp.Shift;

                if (holidayName is not null)
                {
                    records.Add(NoPunch(emp, date, status["HOLIDAY"], holidayName));
                    continue;
                }

                if (weekend)
                {
                    if (rng.NextDouble() < 0.03)
                    {
                        var wIn = new TimeOnly(8, 30).Add(TimeSpan.FromSeconds(rng.Next(0, 90 * 60)));
                        var wOut = new TimeOnly(13, 0).Add(TimeSpan.FromSeconds(rng.Next(0, 120 * 60)));
                        records.Add(Punch(emp, date, wIn, wOut, 0, status["WEEKEND"], "Biometric", rng, "Weekend work (sample)"));
                    }
                    continue;
                }

                if (leaveByEmpDate.TryGetValue((emp.Id, date), out var leaveName))
                {
                    records.Add(NoPunch(emp, date, status["LEAVE"], $"Approved leave: {leaveName}"));
                    continue;
                }

                var habitual = HabituallyLate.Contains(emp.EmployeeCode);
                var roll = rng.NextDouble();
                var inTime = ArrivalTime(shift, habitual, rng);
                var outTime = shift.EndTime.Add(TimeSpan.FromSeconds(rng.Next(-10 * 60, 75 * 60)));
                var breakMinutes = new[] { 30, 45, 60 }[rng.Next(3)];
                var source = SourceFor(rng.NextDouble());
                var onTime = inTime <= shift.StartTime.AddMinutes(shift.GraceMinutes);

                if (roll < 0.035)
                {
                    records.Add(NoPunch(emp, date, status["ABSENT"], "No punch and no approved leave"));
                }
                else if (roll < 0.065)
                {
                    var halfOut = new TimeOnly(12, 30).Add(TimeSpan.FromSeconds(rng.Next(0, 60 * 60)));
                    records.Add(Punch(emp, date, inTime, halfOut, 0, status["HALF_DAY"], source, rng, "Half day"));
                }
                else if (roll < 0.085)
                {
                    records.Add(Punch(emp, date, null, outTime, breakMinutes, status["MISSING_IN"], source, rng, "In-time not recorded"));
                }
                else if (roll < 0.105)
                {
                    records.Add(Punch(emp, date, inTime, null, breakMinutes, status["MISSING_OUT"], source, rng, "Out-time not recorded"));
                }
                else
                {
                    var rec = Punch(emp, date, inTime, outTime, breakMinutes, onTime ? status["PRESENT"] : status["LATE"], source, rng, null);
                    records.Add(rec);

                    var anomaly = rng.NextDouble();
                    if (anomaly < 0.006)
                    {
                        // Duplicate punch from the device a couple of minutes later.
                        var dupIn = inTime.Add(TimeSpan.FromSeconds(rng.Next(60, 180)));
                        var dup = Punch(emp, date, dupIn, outTime, breakMinutes, rec.AttendanceStatusId, "Biometric", rng, "Possible duplicate punch");
                        dup.IsSuspicious = true;
                        records.Add(dup);
                    }
                    else if (anomaly < 0.009)
                    {
                        // Invalid: out-time earlier than in-time (e.g. device clock error).
                        rec.InTime = outTime;
                        rec.OutTime = inTime;
                        rec.WorkMinutes = null;
                        rec.IsSuspicious = true;
                        rec.Remarks = "Invalid: out-time earlier than in-time";
                    }
                    else if (anomaly < 0.011)
                    {
                        // Suspicious clock-in at an unusual hour.
                        rec.InTime = new TimeOnly(2, 0).Add(TimeSpan.FromSeconds(rng.Next(0, 120 * 60)));
                        rec.WorkMinutes = WorkMinutes(rec.InTime, rec.OutTime, breakMinutes);
                        rec.IsSuspicious = true;
                        rec.Remarks = "Suspicious: unusual clock-in hour";
                    }
                }
            }
        }

        _db.ChangeTracker.AutoDetectChangesEnabled = false;
        _db.AttendanceRecords.AddRange(records);
        await SaveAsync($"AttendanceRecords ({records.Count})", ct);
        _db.ChangeTracker.AutoDetectChangesEnabled = true;
    }

    private static TimeOnly ArrivalTime(Shift shift, bool habitualLate, Random rng)
    {
        var p = rng.NextDouble();
        const double exact = 0.08;
        var late = habitualLate ? 0.65 : 0.22;
        if (p < exact) return shift.StartTime;                                                     // exactly on start (e.g. 09:00:00)
        if (p < exact + late) return shift.StartTime.Add(TimeSpan.FromSeconds(rng.Next(1, 50 * 60))); // after start
        return shift.StartTime.Add(TimeSpan.FromSeconds(-rng.Next(1, 55 * 60)));                    // before start
    }

    private static string SourceFor(double r) => r < 0.85 ? "Biometric" : r < 0.93 ? "MobileApp" : "Manual";

    private static int? WorkMinutes(TimeOnly? inTime, TimeOnly? outTime, int breakMinutes)
    {
        if (inTime is null || outTime is null || outTime <= inTime) return null;
        return (int)(outTime.Value - inTime.Value).TotalMinutes - breakMinutes;
    }

    private AttendanceRecord NoPunch(Employee emp, DateOnly date, int statusId, string remarks)
    {
        var created = SriLankaTime.At(date, new TimeOnly(23, 55));
        return new AttendanceRecord
        {
            EmployeeId = emp.Id, AttendanceDate = date, AttendanceStatusId = statusId, ShiftId = emp.ShiftId,
            Source = "System", Remarks = remarks, CreatedAt = created, UpdatedAt = created,
        };
    }

    /// <summary>
    /// Builds a punch record. CreatedAt deliberately differs from InTime: device records sync a few
    /// minutes after the punch, manual entries are keyed in by HR the next morning.
    /// </summary>
    private static AttendanceRecord Punch(Employee emp, DateOnly date, TimeOnly? inTime, TimeOnly? outTime, int breakMinutes,
        int statusId, string source, Random rng, string? remarks)
    {
        DateTimeOffset created, updated;
        if (source == "Manual")
        {
            created = SriLankaTime.At(date.AddDays(1), new TimeOnly(9, 30).Add(TimeSpan.FromMinutes(rng.Next(0, 120))));
            updated = created;
            remarks = remarks is null ? "Manual entry by HR" : $"{remarks}; manual entry by HR";
        }
        else
        {
            var first = inTime ?? outTime!.Value;
            created = SriLankaTime.At(date, first).AddMinutes(rng.Next(1, 11));
            updated = outTime is { } o && inTime is not null ? SriLankaTime.At(date, o).AddMinutes(rng.Next(1, 11)) : created;
        }

        return new AttendanceRecord
        {
            EmployeeId = emp.Id,
            AttendanceDate = date,
            InTime = inTime,
            OutTime = outTime,
            BreakMinutes = breakMinutes,
            WorkMinutes = WorkMinutes(inTime, outTime, breakMinutes),
            AttendanceStatusId = statusId,
            ShiftId = emp.ShiftId,
            Source = source,
            Remarks = remarks,
            CreatedAt = created,
            UpdatedAt = updated,
        };
    }

    // ------------------------------------------------------------------ payroll

    private async Task SeedPayrollAsync(CancellationToken ct)
    {
        var employees = await _db.Employees.Include(e => e.Designation).ToListAsync(ct);
        var existing = (await _db.PayrollSummaries.Select(p => new { p.EmployeeId, p.PayYear, p.PayMonth }).ToListAsync(ct))
            .Select(x => (x.EmployeeId, x.PayYear, x.PayMonth)).ToHashSet();

        foreach (var emp in employees)
        foreach (var month in new[] { 9, 10, 11 })
        {
            if (existing.Contains((emp.Id, 2026, month))) continue;
            var rng = new Random(BaseSeed + emp.Id * 100 + month);
            var basic = emp.BasicSalary;
            var allowances = Math.Round(basic * 0.10m, 2);
            var overtime = (emp.Designation.Grade ?? "E1").StartsWith('M') ? 0m : rng.Next(0, 16) * 1_000m;
            var gross = basic + allowances + overtime;
            var epfEmployee = Math.Round(basic * 0.08m, 2);
            var other = rng.Next(0, 6) * 1_000m;
            var payDate = new DateTimeOffset(2026, month, DateTime.DaysInMonth(2026, month), 17, 0, 0, SriLankaTime.Offset);
            _db.PayrollSummaries.Add(new PayrollSummary
            {
                EmployeeId = emp.Id, PayYear = 2026, PayMonth = month, BasicSalary = basic, Allowances = allowances,
                OvertimePay = overtime, GrossSalary = gross, EpfEmployee = epfEmployee,
                EpfEmployer = Math.Round(basic * 0.12m, 2), Etf = Math.Round(basic * 0.03m, 2),
                OtherDeductions = other, NetSalary = gross - epfEmployee - other,
                CreatedAt = payDate, UpdatedAt = payDate,
            });
        }
        await SaveAsync("PayrollSummaries", ct);
    }

    // ------------------------------------------------------------------ policies

    private async Task SeedPoliciesAsync(CancellationToken ct)
    {
        var categories = await _db.HRPolicyCategories.ToDictionaryAsync(c => c.Name, ct);
        foreach (var (name, _) in Policies.Where(p => !categories.ContainsKey(p.Category)))
        {
            var c = new HRPolicyCategory { Name = name, Description = $"{name} policies.", CreatedAt = _seedTimestamp, UpdatedAt = _seedTimestamp };
            _db.HRPolicyCategories.Add(c);
            categories[name] = c;
        }
        await SaveAsync("HRPolicyCategories", ct);

        var existingCodes = (await _db.HRPolicies.Select(p => p.PolicyCode).ToListAsync(ct)).ToHashSet();
        var effective = new DateOnly(2026, 1, 1);
        for (var i = 0; i < Policies.Length; i++)
        {
            var code = $"POL-{i + 1:000}";
            if (existingCodes.Contains(code)) continue;
            var (category, body) = Policies[i];
            var content = $"{SamplePolicyBanner}\n\n{category} Policy (Sample)\n\n{body}";
            var policy = new HRPolicy
            {
                PolicyCode = code,
                Title = $"{category} Policy (Sample)",
                CategoryId = categories[category].Id,
                Content = content,
                EffectiveDate = effective,
                CurrentVersion = "1.0",
                ApprovalStatus = "Draft",
                SourceDocument = "Generated sample data — no source document",
                IsSample = true,
                CreatedAt = _seedTimestamp,
                UpdatedAt = _seedTimestamp,
            };
            policy.Versions.Add(new HRPolicyVersion
            {
                VersionNumber = "1.0", Content = content, EffectiveDate = effective, ApprovalStatus = "Draft",
                ChangeSummary = "Initial sample version (not company-approved).", CreatedAt = _seedTimestamp, UpdatedAt = _seedTimestamp,
            });
            _db.HRPolicies.Add(policy);
        }
        await SaveAsync("HRPolicies/HRPolicyVersions", ct);
    }

    // ------------------------------------------------------------------ performance, training, documents

    private async Task SeedPerformanceReviewsAsync(CancellationToken ct)
    {
        if (await _db.PerformanceReviews.AnyAsync(ct)) return;
        var rng = new Random(BaseSeed + 4);
        var employees = await _db.Employees.Where(e => e.ReportingManagerId != null).OrderBy(e => e.EmployeeCode).ToListAsync(ct);
        string[] comments =
        {
            "Consistently meets expectations; good teamwork.", "Exceeds targets; ready for additional responsibility.",
            "Meets most objectives; should improve punctuality.", "Strong technical skills; improve documentation.",
            "Reliable and customer-focused.",
        };
        foreach (var e in employees)
        {
            var submitted = new DateTimeOffset(2026, 7, rng.Next(5, 28), 15, 0, 0, SriLankaTime.Offset);
            _db.PerformanceReviews.Add(new PerformanceReview
            {
                EmployeeId = e.Id, ReviewerId = e.ReportingManagerId,
                ReviewPeriodStart = new DateOnly(2026, 1, 1), ReviewPeriodEnd = new DateOnly(2026, 6, 30),
                Rating = 2.5m + rng.Next(0, 6) * 0.5m, Comments = comments[rng.Next(comments.Length)] + " (sample)",
                Status = "Acknowledged", CreatedAt = submitted, UpdatedAt = submitted,
            });
        }
        await SaveAsync("PerformanceReviews", ct);
    }

    private async Task SeedTrainingRecordsAsync(CancellationToken ct)
    {
        if (await _db.TrainingRecords.AnyAsync(ct)) return;
        var rng = new Random(BaseSeed + 5);
        var employees = await _db.Employees.OrderBy(e => e.EmployeeCode).ToListAsync(ct);
        foreach (var e in employees.Where((_, i) => i % 3 != 2))
        {
            var start = new DateOnly(2026, rng.Next(2, 13), rng.Next(1, 25));
            var end = start.AddDays(rng.Next(0, 3));
            var status = end < new DateOnly(2026, 12, 8) ? "Completed" : "Scheduled";
            var created = SriLankaTime.At(start.AddDays(-14), new TimeOnly(10, 0));
            _db.TrainingRecords.Add(new TrainingRecord
            {
                EmployeeId = e.Id, TrainingTitle = TrainingTitles[rng.Next(TrainingTitles.Length)],
                Provider = TrainingProviders[rng.Next(TrainingProviders.Length)], StartDate = start, EndDate = end,
                Status = status, Score = status == "Completed" ? 60 + rng.Next(0, 41) : null,
                CertificateIssued = status == "Completed" && rng.NextDouble() < 0.7,
                CreatedAt = created, UpdatedAt = created,
            });
        }
        await SaveAsync("TrainingRecords", ct);
    }

    private async Task SeedEmployeeDocumentsAsync(CancellationToken ct)
    {
        if (await _db.EmployeeDocuments.AnyAsync(ct)) return;
        var employees = await _db.Employees.OrderBy(e => e.EmployeeCode).ToListAsync(ct);
        foreach (var e in employees)
        {
            var created = SriLankaTime.At(e.DateOfJoining, new TimeOnly(11, 0));
            // Metadata only: no physical files exist for sample documents.
            _db.EmployeeDocuments.Add(new EmployeeDocument
            {
                EmployeeId = e.Id, DocumentType = "Appointment Letter", FileName = $"{e.EmployeeCode}-appointment-letter.pdf",
                StoragePath = $"sample/{e.EmployeeCode}/appointment-letter.pdf", ContentType = "application/pdf",
                FileSizeBytes = 0, CreatedAt = created, UpdatedAt = created,
            });
        }
        await SaveAsync("EmployeeDocuments", ct);
    }

    // ------------------------------------------------------------------ helpers

    private async Task SaveAsync(string what, CancellationToken ct)
    {
        var count = await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Seed {What}: {Count} row(s) written.", what, count);
    }

    private static IEnumerable<DateOnly> EachDay(DateOnly from, DateOnly to)
    {
        for (var d = from; d <= to; d = d.AddDays(1)) yield return d;
    }

    private static bool IsWorkingDay(DateOnly d, HashSet<DateOnly> holidays) =>
        d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(d);

    private static List<DateOnly> PickConsecutiveWorkingDays(List<DateOnly> workingDays, int count, HashSet<DateOnly> taken, Random rng)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var start = rng.Next(0, Math.Max(1, workingDays.Count - count));
            var span = workingDays.Skip(start).Take(count).ToList();
            if (span.Count == count && span.All(d => !taken.Contains(d)) && span[^1].DayNumber - span[0].DayNumber <= count + 2)
            {
                foreach (var d in span) taken.Add(d);
                return span;
            }
        }
        return new List<DateOnly>();
    }
}
