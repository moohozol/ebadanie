namespace Ebadanie.Features.AdventCalendar;

internal static class AdventCalendarSchedule
{
    public const string TimeZoneId = "Europe/Warsaw";
    public const int Year = 2026;
    public const int DayCount = 24;

    public static TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public static int GetUnlockedDayCount(DateTimeOffset utcNow)
    {
        var localDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, TimeZone).DateTime);
        var firstDay = new DateOnly(Year, 12, 1);
        var lastDay = new DateOnly(Year, 12, DayCount);

        if (localDate < firstDay)
        {
            return 0;
        }

        return localDate > lastDay ? DayCount : localDate.Day;
    }

    public static TimeSpan UntilNextLocalMidnight(DateTimeOffset utcNow)
    {
        var localNow = TimeZoneInfo.ConvertTime(utcNow, TimeZone).DateTime;
        var nextMidnight = DateTime.SpecifyKind(localNow.Date.AddDays(1), DateTimeKind.Unspecified);
        var nextMidnightUtc = TimeZoneInfo.ConvertTimeToUtc(nextMidnight, TimeZone);
        var delay = nextMidnightUtc - utcNow.UtcDateTime;

        return delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds(1);
    }
}
