using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Intervals;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Application.Days;

/// <summary>What stands in for the watch on a day without its energy (ADR 0008). It counts towards nothing.</summary>
/// <param name="FromSuunto">Workouts that Suunto did send, before it stopped answering.</param>
/// <param name="FromIntervals">Workouts that only intervals.icu knows.</param>
/// <param name="Night">Null when Suunto has the night, or intervals.icu does not.</param>
public sealed record WatchStandIn(
    IReadOnlyList<WorkoutRecord> FromSuunto, IReadOnlyList<IntervalsWorkout> FromIntervals, IntervalsDay? Night)
{
    /// <remarks>The night and the workouts are chosen apart, because the watch can have sent the night and nothing after it.</remarks>
    /// <param name="hasBurned">Whether the watch data already says what was burned on the day.</param>
    public static WatchStandIn? For(
        DateOnly date, bool hasBurned, bool hasSleep, IReadOnlyList<WorkoutRecord> stored, IntervalsReading intervals)
    {
        var fromSuunto = hasBurned ? [] : stored.Where(workout => workout.Date == date).ToList();
        var fromIntervals = hasBurned
            ? []
            : IntervalsWorkout.WithoutThoseAt(
                stored.Select(workout => new TimeRange(workout.StartedAt, workout.StartedAt.AddSeconds(workout.DurationSeconds))),
                intervals.Workouts.Where(workout => workout.Date == date));
        var night = intervals.Days.GetValueOrDefault(date) is { } day && !hasSleep
            && (day.SleepSeconds is not null || day.Hrv is not null || day.RestingHeartRate is not null)
                ? day
                : null;
        return fromSuunto.Count == 0 && fromIntervals.Count == 0 && night is null
            ? null
            : new WatchStandIn(fromSuunto, fromIntervals, night);
    }
}

/// <summary>One day as far as it is known now.</summary>
/// <param name="Sleep">Nights and naps up to this day, which are stored and so are there before the rest of the watch data.</param>
/// <param name="StandIn">Null when Suunto has everything, or can still answer.</param>
/// <param name="OtherNights">What intervals.icu knows about nights that Suunto does not have.</param>
public sealed record DayReading(
    Day Day,
    WatchData? Watch,
    IReadOnlyList<SleepSession> Sleep,
    UpdatesView Updates,
    WatchStandIn? StandIn = null,
    IReadOnlyDictionary<DateOnly, IntervalsDay>? OtherNights = null);

/// <summary>Puts an account's meals and watch data together into days.</summary>
/// <remarks>
/// Where Fitatu or Suunto has nothing and cannot answer, intervals.icu stands in for it. Which of them is used is decided
/// here and nowhere else.
/// </remarks>
public sealed class DayReader(
    FitatuMeals fitatu,
    SuuntoWatch suunto,
    WatchHistory history,
    IntervalsData intervals,
    ConnectionStore connections,
    TimeProvider clock)
{
    /// <summary>
    /// Reads one day from what is stored, without waiting for Fitatu or Suunto. Newer data is fetched in the background,
    /// each side on its own.
    /// </summary>
    /// <param name="isFollowing">Whether this only asks what the background has brought, and starts nothing for its own sake.</param>
    public async Task<DayReading> ReadDayAsync(
        Account account, DateOnly date, bool isFollowing, CancellationToken cancellationToken)
    {
        // The made-up meals are there at once, in the language of the visitor.
        var meals = account.IsDemo
            ? new MealsReading(await fitatu.FetchDayAsync(account, date, cancellationToken), UpdateState.Done, IsFinal: true)
            : await fitatu.ReadDayAsync(account, date, isFollowing, cancellationToken);
        var watch = await suunto.ReadAsync(account, cancellationToken);

        var firstNight = date.AddDays(1 - DayView.RecentNightCount);
        var other = meals.CannotAnswer || watch.CannotAnswer
            ? await intervals.ReadAsync(account, firstNight, date, cancellationToken)
            : IntervalsReading.None;

        var now = clock.GetUtcNow();
        var timeZone = account.GetTimeZone();
        var (standIn, mealsPending) = Choose(date, meals, other, now, timeZone);
        var day = Day.Create(
            date,
            now,
            timeZone,
            meals.Meals,
            mealsPending: mealsPending || (standIn is null && !meals.IsFinal && meals.State != UpdateState.Done),
            watch.Data,
            watchPending: watch.State is not (UpdateState.Done or UpdateState.Expired),
            standIn);

        // Nights and workouts are stored on their own, also from before the rest of the watch data was.
        var sleep = watch.Data?.Sleep
            ?? (await history.GetSleepAsync(account, firstNight.AddDays(-1), date, cancellationToken)).Select(record => record.ToSession()).ToList();

        // Nobody waits for the watch of a day that is still to come.
        var watchState = day.State == DayState.Future ? UpdateState.Done : watch.State;
        var updates = UpdatesView.From((DataSource.Meals, meals.State), (DataSource.Watch, watchState), (DataSource.Intervals, other.State));
        return watch.CannotAnswer && day.State != DayState.Future
            ? new DayReading(
                day,
                watch.Data,
                sleep,
                updates,
                WatchStandIn.For(
                    date,
                    hasBurned: day.Burned is not null,
                    hasSleep: SleepTotals.For(date, timeZone, sleep) is not null,
                    await history.GetWorkoutsAsync(account, date.AddDays(-1), date, cancellationToken),
                    other),
                other.Days)
            : new DayReading(day, watch.Data, sleep, updates);
    }

    /// <summary>Reads a range of days, using the meals already stored and the watch data already known.</summary>
    /// <param name="isForFile">A file cannot bring itself up to date later, so it waits for new watch data.</param>
    /// <exception cref="ServiceUnavailableException">No watch data is known, and Suunto does not answer.</exception>
    public async Task<(IReadOnlyList<Day> Days, WatchData? Watch, UpdatesView Updates)> ReadRangeAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken, bool isForFile = false)
    {
        var fitatuStatus = await connections.GetStatusAsync(account.Id, ConnectionService.Fitatu, cancellationToken);
        var stored = await fitatu.ReadStoredDaysAsync(account, from, to, cancellationToken);

        // All meals of the demo are stored already, so a day without any is simply empty.
        var canBePending = fitatuStatus != ConnectionStatus.Disconnected && !account.IsDemo;

        var watch = isForFile
            ? new WatchReading(await suunto.TryGetDataAsync(account, cancellationToken), UpdateState.Done)
            : await suunto.ReadOrWaitAsync(account, cancellationToken);
        var other = !account.IsDemo && stored.Values.Any(meals => meals.CannotAnswer)
            ? await intervals.ReadAsync(account, from, to, cancellationToken)
            : IntervalsReading.None;
        var now = clock.GetUtcNow();
        var timeZone = account.GetTimeZone();

        var days = new List<Day>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var meals = stored[date];
            var (standIn, mealsPending) = Choose(date, meals, other, now, timeZone);
            var pending = mealsPending || (standIn is null && meals.Meals is null && canBePending);
            days.Add(Day.Create(date, now, timeZone, meals.Meals, pending, watch.Data, standIn: standIn));
        }

        var mealsState = fitatuStatus == ConnectionStatus.Expired ? UpdateState.Expired : UpdateState.Done;
        return (
            days,
            watch.Data,
            UpdatesView.From((DataSource.Meals, mealsState), (DataSource.Watch, watch.State), (DataSource.Intervals, other.State)));
    }

    /// <summary>What was eaten on the days that say it, by the same rules as everywhere else.</summary>
    public async Task<IReadOnlyList<Eaten>> ReadEatenAsync(Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var stored = await fitatu.ReadStoredDaysAsync(account, from, to, cancellationToken);
        var other = !account.IsDemo && stored.Values.Any(meals => meals.CannotAnswer)
            ? await intervals.ReadAsync(account, from, to, cancellationToken)
            : IntervalsReading.None;
        var (now, timeZone) = (clock.GetUtcNow(), account.GetTimeZone());
        return stored
            .Select(day => (Eaten: EatenCalculator.Calculate(day.Value.Meals ?? []), Other: Choose(day.Key, day.Value, other, now, timeZone)))
            .Select(day => day.Eaten ?? (day.Other is { Total: { } total, IsPending: false } ? Eaten.FromTotal(total) : null))
            .OfType<Eaten>()
            .ToList();
    }

    /// <summary>The total from intervals.icu for a day about which Fitatu cannot say anything.</summary>
    /// <returns>
    /// The total is pending while it, or more of it, may still come. Like meals, it has to be fetched after the day has
    /// ended to be complete.
    /// </returns>
    private static (EatenTotal? Total, bool IsPending) Choose(
        DateOnly date, MealsReading meals, IntervalsReading other, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        if (!meals.CannotAnswer)
        {
            return (null, false);
        }

        var end = DayCalendar.RangeOf(date, timeZone).End;
        var isFinal = other.DaysFetchedAt >= end;
        return other.Days.GetValueOrDefault(date) is { Kilocalories: { } kilocalories } day
            ? (new EatenTotal(kilocalories, day.Protein, day.Fat, day.Carbohydrate), !isFinal && now >= end)
            : (null, !isFinal && other.State == UpdateState.Checking);
    }
}
