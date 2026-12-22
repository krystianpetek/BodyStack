using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Days;

/// <summary>Turns calendar dates in a person's time zone into moments in time and back.</summary>
public static class DayCalendar
{
    public static DateOnly DateOf(DateTimeOffset moment, TimeZoneInfo timeZone)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, timeZone).DateTime);

    /// <summary>The whole day, which lasts 23 or 25 hours when the clocks change.</summary>
    public static TimeRange RangeOf(DateOnly date, TimeZoneInfo timeZone)
        => new(StartOf(date, timeZone), StartOf(date.AddDays(1), timeZone));

    private static DateTimeOffset StartOf(DateOnly date, TimeZoneInfo timeZone)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue);

        // In a few time zones the clocks change at midnight, so midnight is skipped or happens twice.
        while (timeZone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddMinutes(15);
        }

        var offset = timeZone.IsAmbiguousTime(midnight)
            ? timeZone.GetAmbiguousTimeOffsets(midnight).Max()
            : timeZone.GetUtcOffset(midnight);

        return new DateTimeOffset(midnight, offset);
    }
}
