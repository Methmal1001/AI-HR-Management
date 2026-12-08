namespace HRManagement.API.Configuration;

public sealed class AttendanceOptions
{
    public const string SectionName = "Attendance";

    /// <summary>Default arrival cutoff (Asia/Colombo), e.g. "09:00".</summary>
    public string DefaultCutoffTime { get; set; } = "09:00";

    public TimeOnly Cutoff => TimeOnly.Parse(DefaultCutoffTime);
}

public sealed class ReportOptions
{
    public const string SectionName = "Reports";

    /// <summary>Server-side folder where generated Excel reports are saved. Configurable per environment.</summary>
    public string OutputDirectory { get; set; } = string.Empty;
}

public sealed class CorsOptions
{
    public const string SectionName = "Cors";
    public string[] AllowedOrigins { get; set; } = Array.Empty<string>();
}
