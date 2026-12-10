using System.Globalization;

namespace Domain;

public static class BangladeshTime
{
    // Bangladesh uses UTC+6 all year with no daylight saving, so a fixed offset is safe
    // and behaves the same on Windows and Linux servers.
    public static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    public static (DateTime FromUtc, DateTime ToUtc) DayRange(DateOnly day)
    {
        var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Offset);
        return (start.UtcDateTime, start.AddDays(1).UtcDateTime);
    }

    public static DateTime ParseToUtc(string text)
    {
        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value))
            throw new RuleException(ErrorKind.Invalid, "Received time is not a valid date and time.");
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => new DateTimeOffset(value, Offset).UtcDateTime // no offset given: Bangladesh time
        };
    }
}