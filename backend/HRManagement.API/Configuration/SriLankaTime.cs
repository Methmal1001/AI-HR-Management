namespace HRManagement.API.Configuration;

/// <summary>
/// All HR times in this system use Sri Lankan local time (Asia/Colombo, UTC+05:30, no DST).
/// </summary>
public static class SriLankaTime
{
    public static readonly TimeSpan Offset = new(5, 30, 0);

    public static readonly TimeZoneInfo Zone = ResolveZone();

    private static TimeZoneInfo ResolveZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Colombo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Sri Lanka Standard Time"); }
    }

    public static DateTimeOffset Now => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Zone);

    public static DateOnly Today => DateOnly.FromDateTime(Now.DateTime);

    /// <summary>Builds a +05:30 timestamp from a local date and time.</summary>
    public static DateTimeOffset At(DateOnly date, TimeOnly time) =>
        new(date.ToDateTime(time), Offset);
}
