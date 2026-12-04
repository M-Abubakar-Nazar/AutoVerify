namespace AutoVerifyMVC.Services;

public static class PakistanTime
{
    private static readonly TimeZoneInfo Zone = FindZone();

    public static DateTime NowLocal => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

    public static DateTime ToPakistanTime(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
    }

    public static DateTime? ToUtc(DateTime? pakistanLocalTime) => pakistanLocalTime is null
        ? null
        : TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(pakistanLocalTime.Value, DateTimeKind.Unspecified), Zone);

    public static DateTime ToUtc(DateTime pakistanLocalTime) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(pakistanLocalTime, DateTimeKind.Unspecified), Zone);

    private static TimeZoneInfo FindZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi"); }
    }
}
