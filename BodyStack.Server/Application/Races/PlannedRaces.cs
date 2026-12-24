using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Intervals;
using BodyStack.Server.Domain.Races;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Races;

/// <param name="Name">Empty when it has none in intervals.icu.</param>
/// <param name="RaceId">The person's own race that is this one.</param>
/// <param name="SuggestedRaceId">The person's own race that may be this one. Only the person can say.</param>
public sealed record PlannedRaceView(
    string Id, string Name, DateOnly Date, int? DistanceMeters, int? TargetSeconds, Guid? RaceId, Guid? SuggestedRaceId);

public sealed record PlannedRacesView(IReadOnlyList<PlannedRaceView> Races, UpdatesView Updates);

/// <summary>
/// Races in the calendar of intervals.icu next to the person's own. They are only ever offered: nothing here changes a
/// race of the person's own unless the person asks for exactly that.
/// </summary>
public sealed class PlannedRaces(AppDbContext db, IntervalsData intervals, AccountLocks locks, TimeProvider clock)
{
    /// <summary>A race can be entered with the day of the start or of the trip there.</summary>
    private const int DaysApart = 1;

    /// <summary>One with the same name may have been moved to another day.</summary>
    private const int DaysApartWithSameName = 60;

    /// <summary>A marathon is often entered as 42 km.</summary>
    private const double DistanceApart = 0.1;

    /// <returns>Those that are still to come, the nearest first.</returns>
    public async Task<PlannedRacesView> GetAsync(Account account, CancellationToken cancellationToken)
    {
        // Asked before reading, so that a fetch ending in between is not missed.
        var state = await intervals.StartRefreshWhenDueAsync(account, cancellationToken);
        var today = DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());
        var planned = await db.PlannedRaces.AsNoTracking()
            .Where(race => race.AccountId == account.Id && race.Date >= today)
            .OrderBy(race => race.Date).ThenBy(race => race.Id)
            .ToListAsync(cancellationToken);
        var own = await db.Races.AsNoTracking()
            .Where(race => race.AccountId == account.Id)
            .Select(race => new OwnRace(race.Id, race.Name, race.Date, race.DistanceMeters))
            .ToListAsync(cancellationToken);

        // A race that was deleted since is not a pair any more, so the planned one is offered again.
        var taken = planned.Select(race => race.RaceId).OfType<Guid>().ToHashSet();
        var free = own.Where(race => !taken.Contains(race.Id)).ToList();
        var views = new List<PlannedRaceView>();
        foreach (var race in planned)
        {
            var linked = own.Exists(o => o.Id == race.RaceId) ? race.RaceId : null;
            var suggested = linked is null && !race.IsSeparate
                ? free.Where(o => MayBeSame(race, o)).MinBy(o => Math.Abs(o.Date.DayNumber - race.Date.DayNumber))
                : null;
            if (suggested is not null)
            {
                free.Remove(suggested);
            }

            views.Add(new PlannedRaceView(
                race.Id,
                race.Name,
                race.Date,
                race.DistanceMeters is { } meters ? (int)Math.Round(meters) : null,
                race.TargetSeconds,
                linked,
                suggested?.Id));
        }

        return new PlannedRacesView(views, UpdatesView.From((DataSource.Intervals, state)));
    }

    /// <summary>Remembers which of the person's races a planned one is, or that it is none of them.</summary>
    /// <exception cref="RaceNotFoundException">The account has no such planned race, or no such race.</exception>
    public async Task SetRaceAsync(Guid accountId, string id, Guid? raceId, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);
        if (raceId is not null && !await db.Races.AnyAsync(race => race.AccountId == accountId && race.Id == raceId, cancellationToken))
        {
            throw new RaceNotFoundException();
        }

        var changed = await db.PlannedRaces
            .Where(race => race.AccountId == accountId && race.Id == id)
            .ExecuteUpdateAsync(
                set => set.SetProperty(race => race.RaceId, raceId).SetProperty(race => race.IsSeparate, raceId == null), cancellationToken);
        if (changed == 0)
        {
            throw new RaceNotFoundException();
        }
    }

    /// <summary>Moves the person's race to the day it has in intervals.icu. Its route and plan stay as they are.</summary>
    /// <exception cref="RaceNotFoundException">The planned race is gone, or is none of the person's.</exception>
    public async Task UseDateAsync(Guid accountId, string id, CancellationToken cancellationToken)
    {
        using var _ = await LockAsync(accountId, cancellationToken);
        var planned = await db.PlannedRaces.AsNoTracking()
            .SingleOrDefaultAsync(race => race.AccountId == accountId && race.Id == id, cancellationToken);
        var changed = planned?.RaceId is not { } raceId
            ? 0
            : await db.Races
                .Where(race => race.AccountId == accountId && race.Id == raceId)
                .ExecuteUpdateAsync(set => set.SetProperty(race => race.Date, planned.Date), cancellationToken);
        if (changed == 0)
        {
            throw new RaceNotFoundException();
        }
    }

    /// <summary>The time to finish in that intervals.icu says for one of the person's races.</summary>
    public Task<int?> GetTargetAsync(Guid accountId, Guid raceId, CancellationToken cancellationToken)
        => db.PlannedRaces
            .Where(race => race.AccountId == accountId && race.RaceId == raceId)
            .OrderBy(race => race.Id)
            .Select(race => race.TargetSeconds)
            .FirstOrDefaultAsync(cancellationToken);

    private static bool MayBeSame(PlannedRace planned, OwnRace own)
    {
        var isAsLong = planned.DistanceMeters is not { } meters || Math.Abs(meters - own.DistanceMeters) <= DistanceApart * own.DistanceMeters;
        var daysApart = Math.Abs(planned.Date.DayNumber - own.Date.DayNumber);
        var hasSameName = string.Equals(planned.Name, own.Name.Trim(), StringComparison.OrdinalIgnoreCase);
        return isAsLong && daysApart <= (hasSameName ? DaysApartWithSameName : DaysApart);
    }

    /// <summary>The same lock as for storing what was fetched, which would otherwise bring back the old decision.</summary>
    private Task<IDisposable> LockAsync(Guid accountId, CancellationToken cancellationToken)
        => locks.AcquireAsync(accountId, IntervalsData.LockName, cancellationToken);

    private sealed record OwnRace(Guid Id, string Name, DateOnly Date, double DistanceMeters);
}
