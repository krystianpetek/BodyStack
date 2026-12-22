using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Domain.Days;

public enum SleepPartKind
{
    Deep,
    Light,
    Rem,
    Awake,

    /// <summary>Time of a night that the watch did not give any stage.</summary>
    Unknown,

    Nap,
}

/// <summary>A part of the sleep of one day, in whole minutes.</summary>
public sealed record SleepPart(SleepPartKind Kind, int Minutes);

/// <summary>All sleep that belongs to one day.</summary>
/// <param name="Parts">Its stages and naps. In whole minutes, they add up to exactly <see cref="Minutes"/>.</param>
/// <param name="AwakeOutside">Time awake that Suunto did not count into the night. Null when there was none, or it is not known.</param>
public sealed record SleepTotals(
    int NightSeconds,
    int NapSeconds,
    IReadOnlyList<SleepSession> Nights,
    IReadOnlyList<SleepSession> Naps,
    IReadOnlyList<SleepPart> Parts,
    TimeSpan? AwakeOutside)
{
    public int Seconds => NightSeconds + NapSeconds;

    public int Minutes => ToMinutes(Seconds);

    public int NightCount => Nights.Count;

    /// <summary>Adds up the sleep that ended on the given date. Null when there was none.</summary>
    public static SleepTotals? For(DateOnly date, TimeZoneInfo timeZone, IEnumerable<SleepSession> sessions)
    {
        var endedToday = sessions.Where(s => DayCalendar.DateOf(s.End, timeZone) == date).ToLookup(s => s.IsNap);
        if (endedToday.Count == 0)
        {
            return null;
        }

        var nights = endedToday[false].ToList();
        var naps = endedToday[true].ToList();
        var stages = nights.Select(SleepStages.Of).ToList();
        var (nightSeconds, napSeconds) = (Seconds(nights), Seconds(naps));

        return new SleepTotals(
            nightSeconds,
            napSeconds,
            nights,
            naps,
            InMinutes(
                ToMinutes(nightSeconds + napSeconds),
                [
                    (SleepPartKind.Deep, Sum(stages.Select(s => s.Deep))),
                    (SleepPartKind.Light, Sum(stages.Select(s => s.Light))),
                    (SleepPartKind.Rem, Sum(stages.Select(s => s.Rem))),
                    (SleepPartKind.Awake, Sum(stages.Select(s => s.Awake))),
                    (SleepPartKind.Unknown, Sum(stages.Select(s => s.Unknown))),
                    (SleepPartKind.Nap, Sum(naps.Select(s => s.Duration))),
                ]),
            Sum(stages.Select(s => s.AwakeOutside)) is { Ticks: > 0 } outside ? outside : null);

        static int Seconds(IEnumerable<SleepSession> group) => (int)Math.Round(group.Sum(s => s.Duration.TotalSeconds));
    }

    private static List<SleepPart> InMinutes(int total, IReadOnlyList<(SleepPartKind Kind, TimeSpan Time)> parts)
    {
        var minutes = WholeNumbers.Split(total, parts.Select(part => (decimal)part.Time.TotalMinutes).ToList());
        return parts.Zip(minutes, (part, whole) => new SleepPart(part.Kind, whole)).Where(part => part.Minutes > 0).ToList();
    }

    private static TimeSpan Sum(IEnumerable<TimeSpan> times) => times.Aggregate(TimeSpan.Zero, (a, b) => a + b);

    private static int ToMinutes(int seconds) => WholeNumbers.Round(seconds / 60m);

    /// <summary>One night split into stages that together last exactly as long as the night.</summary>
    private sealed record SleepStages(TimeSpan Deep, TimeSpan Light, TimeSpan Rem, TimeSpan Awake, TimeSpan Unknown, TimeSpan AwakeOutside)
    {
        /// <summary>Stages come rounded, so they may miss the length of the night by a little.</summary>
        private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(1);

        public static SleepStages Of(SleepSession night)
        {
            var (deep, light, rem) = (OrZero(night.Deep), OrZero(night.Light), OrZero(night.Rem));
            var left = night.Duration - deep - light - rem;
            if (left < -Tolerance || light + left < TimeSpan.Zero)
            {
                // More stages than sleep. Nobody can tell which are wrong, so none of them is shown.
                return new SleepStages(default, default, default, default, night.Duration, default);
            }

            if (left < TimeSpan.Zero)
            {
                light += left;
                left = TimeSpan.Zero;
            }

            var awake = OrZero(night.Awake);
            return awake <= left + Tolerance
                ? new SleepStages(deep, light, rem, Min(awake, left), left - Min(awake, left), default)
                : new SleepStages(deep, light, rem, default, left, awake);
        }

        private static TimeSpan OrZero(TimeSpan? time) => time ?? TimeSpan.Zero;

        private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;
    }
}
