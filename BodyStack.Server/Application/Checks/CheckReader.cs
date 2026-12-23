using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Application.Weights;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Checks;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Application.Checks;

/// <summary>Gathers a person's own data for the questions of the Check page.</summary>
public sealed class CheckReader(
    DayReader days,
    SuuntoWatch suunto,
    WatchHistory history,
    IntervalsHistory intervals,
    WeightStore weights,
    ConnectionStore connections,
    DemoAnswers demo,
    TimeProvider clock)
{
    /// <summary>A year holds every season once. Older nights say less about the person of today.</summary>
    private const int NightDays = 365;

    /// <exception cref="ConnectionUnavailableException">A connection the question depends on is missing or expired.</exception>
    public Task<(NightCheck Check, UpdatesView Updates)> CompareNightsAsync(Account account, NightQuestion question, CancellationToken cancellationToken)
        => demo.GetAsync(account, question, () => ReadNightsAsync(account, question, cancellationToken), cancellationToken);

    /// <param name="weeks">One of <see cref="WatchCheck.Periods"/>.</param>
    /// <inheritdoc cref="CompareNightsAsync" path="/exception"/>
    public Task<(WatchCheck Check, UpdatesView Updates)> CheckWatchAsync(Account account, int weeks, CancellationToken cancellationToken)
        => demo.GetAsync(account, ("watch", weeks), () => ReadWatchAsync(account, weeks, cancellationToken), cancellationToken);

    private async Task<(NightCheck Check, UpdatesView Updates)> ReadNightsAsync(
        Account account, NightQuestion question, CancellationToken cancellationToken)
    {
        await RequireConnectionsAsync(account, question.NeedsMeals, cancellationToken);

        var today = Today(account);
        var from = today.AddDays(1 - NightDays);
        var (range, _, updates) = await days.ReadRangeAsync(account, from.AddDays(-1), today.AddDays(-1), cancellationToken);
        var sleep = await history.GetSleepAsync(account, from.AddDays(-1), today, cancellationToken);
        var workouts = await history.GetWorkoutsAsync(account, from.AddDays(-1), today.AddDays(-1), cancellationToken);
        return (NightCheck.Run(question, new NightHistory(range, sleep, workouts), from, today), updates);
    }

    private async Task<(WatchCheck Check, UpdatesView Updates)> ReadWatchAsync(
        Account account, int weeks, CancellationToken cancellationToken)
    {
        await RequireConnectionsAsync(account, needsMeals: true, cancellationToken);

        var today = Today(account);
        var from = today.AddDays(-7 * weeks);
        var (range, _, updates) = await days.ReadRangeAsync(account, from, today.AddDays(-1), cancellationToken);
        var stored = await weights.GetAsync(account.Id, from, today, cancellationToken);
        var check = WatchCheck.Run(
            weeks,
            today,
            range.Where(day => day.Balance is not null).Select(day => new EnergyDay(day.Date, day.EatenKilocalories!.Value, day.Burned!.Kilocalories)),
            stored.Select(weight => new Weighing(weight.Date, (double)weight.Kilograms)));
        return (check, updates);
    }

    /// <summary>Without a connection every day would look like one without data, which hides what to do about it.</summary>
    private async Task RequireConnectionsAsync(Account account, bool needsMeals, CancellationToken cancellationToken)
    {
        if ((await suunto.ReadOrWaitAsync(account, cancellationToken)).Data is null)
        {
            await connections.GetCredentialsAsync(account.Id, ConnectionService.Suunto, cancellationToken);
        }

        // Meals fetched earlier stay when Fitatu's connection expires, so only a missing one is in the way. Then the totals
        // from intervals.icu do as well.
        if (needsMeals
            && await connections.GetStatusAsync(account.Id, ConnectionService.Fitatu, cancellationToken) == ConnectionStatus.Disconnected
            && !await intervals.HasFoodAsync(account.Id, cancellationToken))
        {
            throw new ConnectionUnavailableException(ConnectionService.Fitatu, ConnectionStatus.Disconnected);
        }
    }

    private DateOnly Today(Account account) => DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());
}
