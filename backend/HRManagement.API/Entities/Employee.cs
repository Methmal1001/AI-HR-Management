namespace HRManagement.API.Entities;

public class Employee : AuditableEntity
{
    public int Id { get; set; }

    /// <summary>Business identifier, e.g. EMP0001.</summary>
    public string EmployeeCode { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public DateOnly DateOfJoining { get; set; }

    public int DepartmentId { get; set; }
    public int DesignationId { get; set; }

    /// <summary>Permanent, Contract, Probation, Intern.</summary>
    public string EmploymentType { get; set; } = string.Empty;

    /// <summary>Active, OnLeave, Resigned, Terminated.</summary>
    public string EmploymentStatus { get; set; } = string.Empty;

    public int? ReportingManagerId { get; set; }
    public string WorkLocation { get; set; } = string.Empty;
    public int ShiftId { get; set; }
    public decimal BasicSalary { get; set; }

    public Department Department { get; set; } = null!;
    public Designation Designation { get; set; } = null!;
    public Shift Shift { get; set; } = null!;
    public Employee? ReportingManager { get; set; }
    public ICollection<Employee> DirectReports { get; set; } = new List<Employee>();
    public ICollection<AttendanceRecord> AttendanceRecords { get; set; } = new List<AttendanceRecord>();
    public ICollection<EmployeeDocument> Documents { get; set; } = new List<EmployeeDocument>();

    public string FullName => $"{FirstName} {LastName}";
}

public class EmployeeDocument : AuditableEntity
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string StoragePath { get; set; } = string.Empty;
    public string? ContentType { get; set; }
    public long FileSizeBytes { get; set; }

    public Employee Employee { get; set; } = null!;
}
