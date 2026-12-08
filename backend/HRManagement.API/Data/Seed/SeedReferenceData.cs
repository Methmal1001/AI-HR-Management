namespace HRManagement.API.Data.Seed;

/// <summary>
/// Static, fictional reference data used by <see cref="DatabaseSeeder"/>.
/// All people, contact details and addresses are fictional.
/// </summary>
internal static class SeedReferenceData
{
    public static readonly (string Name, string Description)[] Roles =
    {
        ("System Administrator", "Full technical administration of the HR portal."),
        ("HR Portal Operating Officer", "Operates the HR portal day to day: reports, data maintenance, user support."),
        ("HR Manager", "Manages HR operations, approvals and HR policy."),
        ("HR Officer", "Maintains employee, attendance and leave records."),
        ("Employee", "Self-service access to the employee's own records only."),
    };

    public static readonly (string Code, string Name, string Description)[] AttendanceStatuses =
    {
        ("PRESENT", "Present", "Clocked in on or before shift start (plus grace)."),
        ("LATE", "Late", "Clocked in after shift start (plus grace)."),
        ("ABSENT", "Absent", "No punch and no approved leave on a working day."),
        ("LEAVE", "On Leave", "Approved leave."),
        ("HALF_DAY", "Half Day", "Worked approximately half a shift."),
        ("HOLIDAY", "Holiday", "Public / mercantile / Poya holiday."),
        ("WEEKEND", "Weekend Work", "Attendance recorded on a Saturday or Sunday."),
        ("MISSING_IN", "Missing In-Time", "Out-time recorded but in-time missing."),
        ("MISSING_OUT", "Missing Out-Time", "In-time recorded but out-time missing."),
    };

    public static readonly (string Name, TimeOnly Start, TimeOnly End, int Break, int Grace)[] Shifts =
    {
        ("Standard Day", new TimeOnly(9, 0), new TimeOnly(17, 30), 60, 0),
        ("Early Day", new TimeOnly(7, 30), new TimeOnly(16, 0), 60, 0),
    };

    /// <summary>Department → designations (title, grade). The first designation is the department head. Count = employees in dept.</summary>
    public static readonly (string Code, string Name, int Headcount, (string Title, string Grade)[] Designations)[] Departments =
    {
        ("MGT", "Management", 1, new[] { ("General Manager", "M1") }),
        ("HR", "Human Resources", 6, new[] { ("HR Manager", "M2"), ("Senior HR Executive", "S1"), ("HR Executive", "E1"), ("HR Portal Operating Officer", "E1") }),
        ("FIN", "Finance", 6, new[] { ("Finance Manager", "M2"), ("Senior Accountant", "S1"), ("Accounts Executive", "E1") }),
        ("IT", "Information Technology", 9, new[] { ("IT Manager", "M2"), ("Senior Software Engineer", "S1"), ("Software Engineer", "E1"), ("Systems Administrator", "E1") }),
        ("OPS", "Operations", 8, new[] { ("Operations Manager", "M2"), ("Operations Supervisor", "S1"), ("Operations Executive", "E1") }),
        ("SAL", "Sales and Marketing", 8, new[] { ("Sales and Marketing Manager", "M2"), ("Sales Executive", "E1"), ("Marketing Executive", "E1") }),
        ("CS", "Customer Service", 6, new[] { ("Customer Service Manager", "M2"), ("Customer Service Executive", "E1") }),
        ("ADM", "Administration", 3, new[] { ("Administration Manager", "M2"), ("Administrative Officer", "E1"), ("Office Assistant", "A1") }),
        ("PRC", "Procurement", 3, new[] { ("Procurement Manager", "M2"), ("Procurement Executive", "E1") }),
    };

    public static readonly string[] FirstNames =
    {
        "Kasun", "Sanduni", "Tharindu", "Dilani", "Ruwan", "Chamari", "Isuru", "Nadeesha", "Pradeep", "Hiruni",
        "Sajith", "Malsha", "Dinuka", "Ayesha", "Kavindu", "Shehani", "Lahiru", "Nethmi", "Chathura", "Fathima",
        "Arjun", "Thilini", "Gayan", "Ishara", "Janith", "Rashmi", "Supun", "Kavya", "Asela", "Imesha",
        "Ravindu", "Sachini", "Harsha", "Nuwani", "Yasith", "Dulani", "Rizwan", "Priyanka", "Chanaka", "Oshadi",
        "Mahesh", "Tharushi", "Nipun", "Anjali", "Buddhika", "Sewwandi", "Hasitha", "Lakmini", "Shalinda", "Vinoth",
    };

    public static readonly string[] LastNames =
    {
        "Perera", "Fernando", "de Silva", "Jayasinghe", "Wijesinghe", "Bandara", "Herath", "Gunawardena",
        "Kumara", "Ratnayake", "Weerasinghe", "Abeysekara", "Samarasinghe", "Ekanayake", "Karunaratne",
        "Nanayakkara", "Mendis", "Rodrigo", "Pieris", "Hettiarachchi", "Liyanage", "Amarasinghe", "Nazeer",
        "Krishnan", "Pathirana",
    };

    public static readonly string[] Streets =
    {
        "Temple Road", "Lake Drive", "Station Road", "Flower Lane", "Hill Street", "Park Avenue",
        "Galle Road", "Kandy Road", "Church Lane", "Green Path", "Rose Gardens", "School Lane",
    };

    public static readonly string[] Towns =
    {
        "Colombo 05", "Nugegoda", "Maharagama", "Dehiwala", "Kotte", "Kelaniya", "Wattala",
        "Moratuwa", "Battaramulla", "Kandy", "Galle", "Negombo", "Panadura", "Kadawatha",
    };

    public static readonly (string Code, string Name, decimal Days, bool Paid, bool Doc)[] LeaveTypes =
    {
        ("ANNUAL", "Annual Leave", 14m, true, false),
        ("CASUAL", "Casual Leave", 7m, true, false),
        ("MEDICAL", "Medical Leave", 7m, true, true),
        ("MATERNITY", "Maternity Leave", 84m, true, true),
        ("PATERNITY", "Paternity Leave", 3m, true, false),
        ("NOPAY", "No-Pay Leave", 0m, false, false),
    };

    private const string HolidayNote = "Sample holiday date for testing — verify against the official Sri Lanka government holiday calendar.";

    public static readonly (DateOnly Date, string Name, string Type, string Note)[] Holidays =
    {
        (new DateOnly(2026, 9, 26), "Binara Full Moon Poya Day", "Poya", HolidayNote),
        (new DateOnly(2026, 10, 26), "Vap Full Moon Poya Day", "Poya", HolidayNote),
        (new DateOnly(2026, 11, 8), "Deepavali Festival Day", "Public", HolidayNote),
        (new DateOnly(2026, 11, 24), "Il Full Moon Poya Day", "Poya", HolidayNote),
        (new DateOnly(2026, 12, 23), "Unduvap Full Moon Poya Day", "Poya", HolidayNote),
        (new DateOnly(2026, 12, 25), "Christmas Day", "Public", HolidayNote),
    };

    public static readonly string[] TrainingTitles =
    {
        "Workplace Health and Safety Fundamentals", "Data Protection Awareness", "Effective Communication",
        "Leadership Essentials", "Advanced Excel for Business", "Customer Service Excellence",
        "Secure Coding Practices", "Time Management", "Conflict Resolution", "Procurement Best Practices",
    };

    public static readonly string[] TrainingProviders =
    {
        "Internal L&D Team", "Sample Training Institute", "Online Learning Platform",
    };

    /// <summary>The 22 sample HR policy categories and their SAMPLE policy text.</summary>
    public static readonly (string Category, string Body)[] Policies =
    {
        ("Attendance and Punctuality",
            "Employees are expected to record their attendance using the approved attendance system at the start and end of each working day. " +
            "Repeated failure to record attendance or repeated late arrival will be reviewed by the reporting manager and HR."),
        ("Working Hours",
            "The standard working day is 09:00 to 17:30, Monday to Friday, including a one-hour meal break. " +
            "Departments operating different shifts will publish their shift schedules, approved by HR."),
        ("Late Arrival",
            "An arrival after the employee's scheduled shift start time is recorded as a late arrival. " +
            "Three or more late arrivals within a calendar month may result in a discussion with the reporting manager. Persistent lateness may be handled under the Disciplinary Procedures policy."),
        ("Early Departure",
            "Employees must obtain prior approval from their reporting manager before leaving before the end of their shift. " +
            "Unapproved early departures are recorded and may be treated as short leave or half-day leave."),
        ("Annual Leave",
            "Eligible employees receive an annual leave entitlement of 14 working days per calendar year (sample figure). " +
            "Annual leave must be applied for through the HR portal at least seven days in advance and approved by the reporting manager."),
        ("Casual Leave",
            "Eligible employees receive 7 days of casual leave per calendar year (sample figure) for unforeseen personal matters. " +
            "Casual leave should be applied for as early as possible and not more than two consecutive days at a time."),
        ("Medical Leave",
            "Employees who are unable to work due to illness may take medical leave. " +
            "Medical leave of more than two consecutive days must be supported by a medical certificate submitted to HR."),
        ("Maternity and Paternity Leave",
            "Employees are entitled to maternity and paternity leave as described in this sample policy. " +
            "Employees should notify HR as early as practical so that arrangements can be made. Entitlements shown in this system are sample values only."),
        ("Public Holidays",
            "The organisation observes public, bank, mercantile and Poya holidays as published in the official government calendar. " +
            "Employees required to work on a holiday will be compensated as described in the Overtime policy."),
        ("Overtime",
            "Overtime must be approved in advance by the reporting manager. " +
            "Approved overtime is recorded in the attendance system and processed with the monthly payroll."),
        ("Work from Home",
            "Work from home may be approved by the reporting manager where the role allows it. " +
            "Employees working from home must be reachable during working hours and must follow the Data Protection policy."),
        ("Employee Conduct",
            "Employees are expected to act with honesty, respect and professionalism towards colleagues, customers and partners. " +
            "Harassment, discrimination and misuse of company resources are not acceptable."),
        ("Disciplinary Procedures",
            "Breaches of policy are handled through a fair process: informal discussion, written warning, final written warning and, where justified, termination. " +
            "Employees have the right to be informed of the allegation and to respond before a decision is made."),
        ("Recruitment",
            "Vacancies are approved by the department head and HR before advertising. " +
            "Selection is based on merit, using structured interviews and documented evaluation criteria."),
        ("Probation",
            "New employees normally serve a probation period of six months (sample figure). " +
            "Performance is reviewed before the end of probation and confirmation is communicated in writing."),
        ("Resignation",
            "Employees wishing to resign must submit a written resignation to their reporting manager and HR, observing the notice period in their contract. " +
            "An exit interview and handover of company property are completed before the final working day."),
        ("Termination",
            "Employment may be terminated in accordance with the employment contract and the Disciplinary Procedures policy. " +
            "All terminations are reviewed by HR before being communicated."),
        ("Payroll",
            "Salaries are paid monthly by bank transfer. Statutory contributions are deducted and remitted as required. " +
            "Payroll queries should be directed to HR or Finance through the HR portal."),
        ("Performance Evaluation",
            "Performance is evaluated at least once a year against agreed objectives. " +
            "Ratings are on a 1 to 5 scale and are discussed with the employee before being finalised."),
        ("Training",
            "The organisation supports training that is relevant to the employee's role and development plan. " +
            "Training requests are approved by the reporting manager and recorded in the HR portal."),
        ("Data Protection",
            "Employee and customer personal data must only be accessed for authorised business purposes. " +
            "HR data must not be copied to personal devices or shared outside approved systems."),
        ("Workplace Health and Safety",
            "Employees must follow safety instructions and report hazards, accidents and near misses immediately. " +
            "First-aid facilities and emergency procedures are displayed at each work location."),
    };

    public const string SamplePolicyBanner =
        "SAMPLE POLICY — FOR DEMONSTRATION AND TESTING ONLY. This text was generated as sample data. " +
        "It is NOT a company-approved policy and does NOT represent legal requirements or legal advice.";
}
