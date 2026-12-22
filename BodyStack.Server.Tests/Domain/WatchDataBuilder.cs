using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Tests.Domain;

/// <summary>Made-up watch data. The profile gives exactly 2400 kcal of resting energy per day, so 100 per hour.</summary>
internal static class WatchDataBuilder
{
    public static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    /// <summary>10 * 128.5 + 6.25 * 200 - 5 * 28 + 5 = 2400 for everyone aged 28.</summary>
    public static BodyProfile Profile(int year = 2025) => new(128.5, 200, new DateOnly(year - 28, 1, 1), "MALE");

    /// <summary>A time in Warsaw, written as "2025-05-12 08:00".</summary>
    public static DateTimeOffset At(string local)
    {
        var time = DateTime.ParseExact(local, "yyyy-MM-dd HH:mm", null);
        return new DateTimeOffset(time, Warsaw.GetUtcOffset(time));
    }

    /// <summary>Samples of 10 kcal and 100 steps for every ten minutes in the range.</summary>
    public static List<ActivitySample> Samples(DateTimeOffset from, DateTimeOffset to, double kilocalories = 10)
    {
        var samples = new List<ActivitySample>();
        for (var start = from; start < to; start += ActivitySample.Length)
        {
            samples.Add(new ActivitySample(start, kilocalories, 100, 1.2, null));
        }

        return samples;
    }

    public static Workout Workout(DateTimeOffset start, double minutes, double? kilocalories, string id = "workout")
        => new(id, "running", start, TimeSpan.FromMinutes(minutes), kilocalories, 5000, 40, 30, 140, 170, []);

    public static WatchData Watch(
        IReadOnlyList<ActivitySample>? activity = null,
        IReadOnlyList<Workout>? workouts = null,
        IReadOnlyList<SleepSession>? sleep = null)
        => new(activity ?? [], workouts ?? [], sleep ?? [], Profile());
}
