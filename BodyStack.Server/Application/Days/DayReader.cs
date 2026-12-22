using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Domain.Watch;

namespace BodyStack.Server.Application.Days;

/// <summary>Puts an account's meals and watch data together into days.</summary>
public sealed class DayReader(
    FitatuMeals fitatu,
    SuuntoWatch suunto,
    ConnectionStore connections,
    TimeProvider clock)
{
    /// <summary>Reads one day, with its meals fresh from Fitatu.</summary>
    /// <remarks>When the Fitatu connection is missing or expired, meals fetched earlier are used if there are any.</remarks>
    public async Task<(Day Day, WatchData? Watch)> ReadDayAsync(Account account, DateOnly date, CancellationToken cancellationToken)
    {
        IReadOnlyList<Meal>? meals;
        try
        {
            meals = await fitatu.FetchDayAsync(account, date, cancellationToken);
        }
        catch (ConnectionUnavailableException)
        {
            var stored = await fitatu.GetStoredAsync(account.Id, date, date, cancellationToken);
            meals = stored.GetValueOrDefault(date)?.Meals;
        }

        var watch = await suunto.TryGetDataAsync(account, cancellationToken);
        var day = Day.Create(date, clock.GetUtcNow(), account.GetTimeZone(), meals, mealsPending: false, watch);
        return (day, watch);
    }

    /// <summary>Reads a range of days, using the meals already stored.</summary>
    public async Task<(IReadOnlyList<Day> Days, WatchData? Watch)> ReadRangeAsync(
        Account account, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var fitatuStatus = await connections.GetStatusAsync(account.Id, ConnectionService.Fitatu, cancellationToken);
        var stored = await fitatu.GetStoredAsync(account.Id, from, to, cancellationToken);

        // All meals of the demo are stored already, so a day without any is simply empty.
        var canBePending = fitatuStatus != ConnectionStatus.Disconnected && !account.IsDemo;

        var watch = await suunto.TryGetDataAsync(account, cancellationToken);
        var now = clock.GetUtcNow();
        var timeZone = account.GetTimeZone();

        var days = new List<Day>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var meals = stored.GetValueOrDefault(date)?.Meals;
            var pending = meals is null && canBePending;
            days.Add(Day.Create(date, now, timeZone, meals, pending, watch));
        }

        return (days, watch);
    }
}
