using HRManagement.API.Entities;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Data;

public class HRDbContext : DbContext
{
    public HRDbContext(DbContextOptions<HRDbContext> options) : base(options) { }

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Designation> Designations => Set<Designation>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeDocument> EmployeeDocuments => Set<EmployeeDocument>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<AttendanceStatus> AttendanceStatuses => Set<AttendanceStatus>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<LeaveApplication> LeaveApplications => Set<LeaveApplication>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<PayrollSummary> PayrollSummaries => Set<PayrollSummary>();
    public DbSet<HRPolicy> HRPolicies => Set<HRPolicy>();
    public DbSet<HRPolicyCategory> HRPolicyCategories => Set<HRPolicyCategory>();
    public DbSet<HRPolicyVersion> HRPolicyVersions => Set<HRPolicyVersion>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<PerformanceReview> PerformanceReviews => Set<PerformanceReview>();
    public DbSet<TrainingRecord> TrainingRecords => Set<TrainingRecord>();
    public DbSet<DisciplinaryRecord> DisciplinaryRecords => Set<DisciplinaryRecord>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<AIConversation> AIConversations => Set<AIConversation>();
    public DbSet<AIMessage> AIMessages => Set<AIMessage>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<decimal>().HavePrecision(18, 2);
        builder.Properties<string>().HaveMaxLength(256);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // ---------- Organization ----------
        b.Entity<Department>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(500);
        });

        b.Entity<Designation>(e =>
        {
            e.HasIndex(x => new { x.DepartmentId, x.Title }).IsUnique();
            e.Property(x => x.Title).HasMaxLength(100);
            e.Property(x => x.Grade).HasMaxLength(20);
            e.HasOne(x => x.Department).WithMany(d => d.Designations).HasForeignKey(x => x.DepartmentId);
        });

        b.Entity<Shift>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(50);
        });

        // ---------- Employees ----------
        b.Entity<Employee>(e =>
        {
            e.Ignore(x => x.FullName);
            e.HasIndex(x => x.EmployeeCode).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => new { x.LastName, x.FirstName });
            e.Property(x => x.EmployeeCode).HasMaxLength(20);
            e.Property(x => x.FirstName).HasMaxLength(100);
            e.Property(x => x.LastName).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.PhoneNumber).HasMaxLength(30);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.EmploymentType).HasMaxLength(30);
            e.Property(x => x.EmploymentStatus).HasMaxLength(30);
            e.Property(x => x.WorkLocation).HasMaxLength(100);

            e.HasOne(x => x.Department).WithMany(d => d.Employees).HasForeignKey(x => x.DepartmentId);
            e.HasOne(x => x.Designation).WithMany(d => d.Employees).HasForeignKey(x => x.DesignationId);
            e.HasOne(x => x.Shift).WithMany(s => s.Employees).HasForeignKey(x => x.ShiftId);
            e.HasOne(x => x.ReportingManager).WithMany(m => m.DirectReports).HasForeignKey(x => x.ReportingManagerId);
        });

        b.Entity<EmployeeDocument>(e =>
        {
            e.Property(x => x.DocumentType).HasMaxLength(50);
            e.Property(x => x.FileName).HasMaxLength(255);
            e.Property(x => x.StoragePath).HasMaxLength(500);
            e.Property(x => x.ContentType).HasMaxLength(100);
            e.HasOne(x => x.Employee).WithMany(m => m.Documents).HasForeignKey(x => x.EmployeeId);
        });

        // ---------- Attendance ----------
        b.Entity<AttendanceStatus>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.Name).HasMaxLength(50);
        });

        b.Entity<AttendanceRecord>(e =>
        {
            // Intentionally NOT unique: duplicate punches must be stored and reported.
            e.HasIndex(x => new { x.EmployeeId, x.AttendanceDate });
            e.HasIndex(x => x.AttendanceDate);
            e.Property(x => x.InTime).HasColumnType("time(0)");
            e.Property(x => x.OutTime).HasColumnType("time(0)");
            e.Property(x => x.Source).HasMaxLength(30);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.HasOne(x => x.Employee).WithMany(m => m.AttendanceRecords).HasForeignKey(x => x.EmployeeId);
            e.HasOne(x => x.AttendanceStatus).WithMany().HasForeignKey(x => x.AttendanceStatusId);
            e.HasOne(x => x.Shift).WithMany().HasForeignKey(x => x.ShiftId);
        });

        // ---------- Leave & holidays ----------
        b.Entity<LeaveType>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.AnnualEntitlementDays).HasPrecision(5, 1);
        });

        b.Entity<LeaveBalance>(e =>
        {
            e.Ignore(x => x.RemainingDays);
            e.HasIndex(x => new { x.EmployeeId, x.LeaveTypeId, x.Year }).IsUnique();
            e.Property(x => x.EntitledDays).HasPrecision(5, 1);
            e.Property(x => x.UsedDays).HasPrecision(5, 1);
        });

        b.Entity<LeaveApplication>(e =>
        {
            e.HasIndex(x => new { x.EmployeeId, x.StartDate });
            e.Property(x => x.TotalDays).HasPrecision(5, 1);
            e.Property(x => x.Reason).HasMaxLength(500);
            e.Property(x => x.Status).HasMaxLength(20);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId);
            e.HasOne(x => x.ApprovedBy).WithMany().HasForeignKey(x => x.ApprovedById);
        });

        b.Entity<Holiday>(e =>
        {
            e.HasIndex(x => x.HolidayDate).IsUnique();
            e.Property(x => x.Name).HasMaxLength(150);
            e.Property(x => x.HolidayType).HasMaxLength(30);
            e.Property(x => x.Description).HasMaxLength(500);
        });

        // ---------- Payroll ----------
        b.Entity<PayrollSummary>(e =>
        {
            e.HasIndex(x => new { x.EmployeeId, x.PayYear, x.PayMonth }).IsUnique();
        });

        // ---------- Policies ----------
        b.Entity<HRPolicyCategory>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(500);
        });

        b.Entity<HRPolicy>(e =>
        {
            e.HasIndex(x => x.PolicyCode).IsUnique();
            e.Property(x => x.PolicyCode).HasMaxLength(20);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Content).HasColumnType("nvarchar(max)");
            e.Property(x => x.CurrentVersion).HasMaxLength(20);
            e.Property(x => x.ApprovalStatus).HasMaxLength(30);
            e.Property(x => x.SourceDocument).HasMaxLength(500);
            e.HasOne(x => x.Category).WithMany(c => c.Policies).HasForeignKey(x => x.CategoryId);
        });

        b.Entity<HRPolicyVersion>(e =>
        {
            e.HasIndex(x => new { x.HRPolicyId, x.VersionNumber }).IsUnique();
            e.Property(x => x.VersionNumber).HasMaxLength(20);
            e.Property(x => x.Content).HasColumnType("nvarchar(max)");
            e.Property(x => x.ApprovalStatus).HasMaxLength(30);
            e.Property(x => x.ChangeSummary).HasMaxLength(500);
            e.HasOne(x => x.HRPolicy).WithMany(p => p.Versions).HasForeignKey(x => x.HRPolicyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- Security ----------
        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.EmployeeId).IsUnique().HasFilter("[EmployeeId] IS NOT NULL");
            e.Property(x => x.Username).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.PasswordHash).HasMaxLength(500);
        });

        b.Entity<Role>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(500);
        });

        b.Entity<UserRole>(e =>
        {
            e.HasKey(x => new { x.UserId, x.RoleId });
            e.HasOne(x => x.User).WithMany(u => u.UserRoles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Role).WithMany(r => r.UserRoles).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AuditLog>(e =>
        {
            e.HasIndex(x => x.Timestamp);
            e.HasIndex(x => new { x.EntityName, x.EntityId });
            e.Property(x => x.Action).HasMaxLength(100);
            e.Property(x => x.EntityName).HasMaxLength(100);
            e.Property(x => x.EntityId).HasMaxLength(100);
            e.Property(x => x.Details).HasColumnType("nvarchar(max)");
            e.Property(x => x.IpAddress).HasMaxLength(64);
        });

        // ---------- Performance & training ----------
        b.Entity<PerformanceReview>(e =>
        {
            e.Property(x => x.Rating).HasPrecision(3, 1);
            e.Property(x => x.Comments).HasMaxLength(2000);
            e.Property(x => x.Status).HasMaxLength(20);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId);
            e.HasOne(x => x.Reviewer).WithMany().HasForeignKey(x => x.ReviewerId);
        });

        b.Entity<TrainingRecord>(e =>
        {
            e.Property(x => x.TrainingTitle).HasMaxLength(200);
            e.Property(x => x.Provider).HasMaxLength(150);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.Score).HasPrecision(5, 2);
        });

        // ---------- Disciplinary & settings ----------
        b.Entity<DisciplinaryRecord>(e =>
        {
            e.HasIndex(x => x.CaseNumber).IsUnique();
            e.HasIndex(x => new { x.EmployeeId, x.IncidentDate });
            e.Property(x => x.CaseNumber).HasMaxLength(30);
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.ActionTaken).HasMaxLength(50);
            e.Property(x => x.Status).HasMaxLength(20);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId);
            e.HasOne(x => x.IssuedBy).WithMany().HasForeignKey(x => x.IssuedById);
        });

        b.Entity<SystemSetting>(e =>
        {
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.Value).HasMaxLength(500);
            e.Property(x => x.Description).HasMaxLength(500);
        });

        b.Entity<AIConversation>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.IsActive });
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
        });

        b.Entity<AIMessage>(e =>
        {
            e.HasIndex(x => new { x.ConversationId, x.Timestamp });
            e.Property(x => x.Role).HasMaxLength(20);
            e.Property(x => x.Content).HasColumnType("nvarchar(max)");
            e.Property(x => x.Metadata).HasColumnType("nvarchar(max)");
            e.HasOne(x => x.Conversation).WithMany(c => c.Messages).HasForeignKey(x => x.ConversationId);
        });

        // HR records must never be removed by cascading deletes (avoids multiple cascade paths too).
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
        {
            var owner = fk.DeclaringEntityType.ClrType;
            if (owner != typeof(UserRole) && owner != typeof(HRPolicyVersion))
                fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
