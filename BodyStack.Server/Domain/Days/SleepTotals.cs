using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Days;

public sealed record SleepTotals(int NightSeconds, int NapSeconds, int NightCount, int NapCount)
{
    public int Seconds => NightSeconds + NapSeconds;

    /// <summary>Adds up the sleep that ended on the given date. Null when there was none.</summary>
    public static SleepTotals? For(DateOnly date, TimeZoneInfo timeZone, IEnumerable<SleepSession> sessions)
    {
        var endedToday = sessions.Where(s => DayCalendar.DateOf(s.End, timeZone) == date).ToLookup(s => s.IsNap);
        if (endedToday.Count == 0)
        {
            return null;
        }

        return new SleepTotals(
            Seconds(endedToday[false]),
            Seconds(endedToday[true]),
            endedToday[false].Count(),
            endedToday[true].Count());

        static int Seconds(IEnumerable<SleepSession> group) => (int)Math.Round(group.Sum(s => s.Duration.TotalSeconds));
    }
}
