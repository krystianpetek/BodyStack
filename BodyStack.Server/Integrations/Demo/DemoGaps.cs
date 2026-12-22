namespace BodyStack.Server.Integrations.Demo;

/// <summary>
/// The two incomplete days of every month: one on which nothing was entered in Fitatu, and one on which the watch
/// stayed at home. Both fall within the first days of the month, so the current month shows them early.
/// </summary>
internal static class DemoGaps
{
    /// <summary>A gap shows only once its day is this many days old, so the latest days of the demo are always whole.</summary>
    public const int ShownAfterDays = 3;

    public static bool WithoutWatch(DateOnly date) => date == DayWithoutWatch(date);

    public static bool WithoutMeals(DateOnly date)
    {
        // Two days away from the day without the watch.
        var withoutWatch = DayWithoutWatch(date);
        var weekday = withoutWatch.DayOfWeek == DayOfWeek.Monday ? DayOfWeek.Wednesday : DayOfWeek.Tuesday;
        return date == FirstWeekday(date, weekday);
    }

    /// <summary>A Monday or a Friday, which are rest days, so no workout gets lost.</summary>
    private static DateOnly DayWithoutWatch(DateOnly date)
    {
        var firstOfMonth = new DateOnly(date.Year, date.Month, 1);
        var weekday = new DemoDice(firstOfMonth, DemoPurpose.Gaps).Chance(0.5) ? DayOfWeek.Monday : DayOfWeek.Friday;
        return FirstWeekday(date, weekday);
    }

    /// <summary>The first such weekday from the 2nd of the month on.</summary>
    private static DateOnly FirstWeekday(DateOnly date, DayOfWeek weekday)
    {
        var second = new DateOnly(date.Year, date.Month, 2);
        return second.AddDays(((int)weekday - (int)second.DayOfWeek + 7) % 7);
    }
}
