using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Application.Days;

/// <summary>One day as far as it is known now.</summary>
/// <param name="Sleep">Nights and naps up to this day, which are stored and so are there before the rest of the watch data.</param>
public sealed record DayReading(Day Day, WatchData? Watch, IReadOnlyList<SleepSession> Sleep, UpdatesView Updates);

/// <summary>Puts an account's meals and watch data together into days.</summary>
public sealed class DayReader(
    FitatuMeals fitatu,
    SuuntoWatch suunto,
    WatchHistory history,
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

        var now = clock.GetUtcNow();
        var timeZone = account.GetTimeZone();
        var day = Day.Create(
            date,
            now,
            timeZone,
            meals.Meals,
            mealsPending: !meals.IsFinal && meals.State != UpdateState.Done,
            watch.Data,
            watchPending: watch.State != UpdateState.Done);

        var sleep = watch.Data?.Sleep;
        if (sleep is null && watch.State != UpdateState.Done)
        {
            var stored = await history.GetSleepAsync(account, date.AddDays(-DayView.RecentNightCount), date, cancellationToken);
            sleep = stored.Select(record => record.ToSession()).ToList();
        }

        // Nobody waits for the watch of a day that is still to come.
        var watchState = day.State == DayState.Future ? UpdateState.Done : watch.State;
        return new DayReading(
            day, watch.Data, sleep ?? [], UpdatesView.From((DataSource.Meals, meals.State), (DataSource.Watch, watchState)));
    }

    /// <summary>Reads a range of days, using the meals already stored and the watch data already known.</summary>
    /// <param name="isForFile">A file cannot bring itself up to date later, so it waits for new watch data.</param>
    /// <exception cref="ServiceUnavailableException">No watch data is known, and Suunto does not answer.</exception>
    public async Task<(IReadOnlyList<Day> Days, WatchData? Watch, UpdatesView Updates)> ReadRangeAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken, bool isForFile = false)
    {
        var fitatuStatus = await connections.GetStatusAsync(account.Id, ConnectionService.Fitatu, cancellationToken);
        var stored = await fitatu.GetStoredAsync(account.Id, from, to, cancellationToken);

        // All meals of the demo are stored already, so a day without any is simply empty.
        var canBePending = fitatuStatus != ConnectionStatus.Disconnected && !account.IsDemo;

        var watch = isForFile
            ? new WatchReading(await suunto.TryGetDataAsync(account, cancellationToken), UpdateState.Done)
            : await suunto.ReadOrWaitAsync(account, cancellationToken);
        var now = clock.GetUtcNow();
        var timeZone = account.GetTimeZone();

        var days = new List<Day>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var meals = stored.GetValueOrDefault(date)?.Meals;
            var pending = meals is null && canBePending;
            days.Add(Day.Create(date, now, timeZone, meals, pending, watch.Data));
        }

        var mealsState = fitatuStatus == ConnectionStatus.Expired ? UpdateState.Expired : UpdateState.Done;
        return (days, watch.Data, UpdatesView.From((DataSource.Meals, mealsState), (DataSource.Watch, watch.State)));
    }
}
