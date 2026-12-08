namespace HRManagement.API.Entities;

public class PayrollSummary : AuditableEntity
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int PayYear { get; set; }
    public int PayMonth { get; set; }
    public decimal BasicSalary { get; set; }
    public decimal Allowances { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal GrossSalary { get; set; }
    public decimal EpfEmployee { get; set; }
    public decimal EpfEmployer { get; set; }
    public decimal Etf { get; set; }
    public decimal OtherDeductions { get; set; }
    public decimal NetSalary { get; set; }

    public Employee Employee { get; set; } = null!;
}
