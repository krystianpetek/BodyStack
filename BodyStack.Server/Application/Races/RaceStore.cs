using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Races;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Integrations.Demo;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Races;

/// <summary>An account's races. Another account's race is the same as none.</summary>
public sealed class RaceStore(AppDbContext db, AccountLocks locks, TimeProvider clock)
{
    public const int MaxRaces = 30;

    private static readonly Guid DemoRaceId = new("de300000-0000-4000-8000-000000000001");

    /// <returns>Oldest first.</returns>
    public async Task<IReadOnlyList<Race>> GetAllAsync(Account account, CancellationToken cancellationToken)
    {
        var races = await db.Races.AsNoTracking()
            .Where(race => race.AccountId == account.Id)
            .OrderBy(race => race.Date).ThenBy(race => race.Id)
            .ToListAsync(cancellationToken);

        // Like the names of the demo's food, the name of its race follows the language of the request.
        foreach (var race in races.Where(_ => account.IsDemo))
        {
            race.Name = new DemoStory(account.GetTimeZone(), clock).GetNextRace().Name.Localized;
        }

        return races;
    }

    /// <exception cref="TooManyRacesException">An old race has to be deleted first.</exception>
    public async Task AddAsync(Race race, CancellationToken cancellationToken)
    {
        using var _ = await locks.AcquireAsync(race.AccountId, "races", cancellationToken);
        if (await db.Races.CountAsync(r => r.AccountId == race.AccountId, cancellationToken) >= MaxRaces)
        {
            throw new TooManyRacesException();
        }

        db.Races.Add(race);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <exception cref="RaceNotFoundException">The account has no such race.</exception>
    public async Task SetPlanAsync(Guid accountId, Guid id, RacePlan plan, CancellationToken cancellationToken)
    {
        var race = await db.Races.SingleOrDefaultAsync(r => r.AccountId == accountId && r.Id == id, cancellationToken)
            ?? throw new RaceNotFoundException();
        race.Plan = plan;
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task DeleteAsync(Guid accountId, Guid id, CancellationToken cancellationToken)
        => db.Races.Where(race => race.AccountId == accountId && race.Id == id).ExecuteDeleteAsync(cancellationToken);

    /// <summary>Makes the race of the demo the one its story is about.</summary>
    internal async Task SetDemoRaceAsync(Guid accountId, DemoRace story, CancellationToken cancellationToken)
    {
        var race = await db.Races.SingleOrDefaultAsync(r => r.AccountId == accountId && r.Id == DemoRaceId, cancellationToken);
        if (race is null)
        {
            race = new Race { AccountId = accountId, Id = DemoRaceId, Name = story.Name.English };
            db.Races.Add(race);
        }

        race.Date = story.Date;
        race.DistanceMeters = story.Kilometers * 1000;
        race.AscentMeters = story.AscentMeters;
        if (race.Heights is null || !race.Heights.SequenceEqual(DemoRaceProfile.Heights))
        {
            race.Heights = [.. DemoRaceProfile.Heights];
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
