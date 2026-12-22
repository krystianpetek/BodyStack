using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Races;
using BodyStack.Server.Application.Weights;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Integrations.Demo;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Demo;

/// <summary>
/// Keeps the meals, weights and the planned race of the whole demo stored, so visitors never have to wait for them. Runs before the server
/// starts to answer, and again on the first request after a meal, a weighing or midnight has changed the story.
/// </summary>
public sealed class DemoData(IServiceScopeFactory scopes, TimeProvider clock) : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    private sealed record Update(DateOnly Date, DateTimeOffset ValidUntil);

    private volatile Update? _last;

    public async Task BringUpToDateAsync(CancellationToken cancellationToken)
    {
        if (IsUpToDate())
        {
            return;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (!IsUpToDate())
            {
                _last = await UpdateAsync(_last, cancellationToken);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose() => _lock.Dispose();

    private bool IsUpToDate() => _last is { } last && clock.GetUtcNow() < last.ValidUntil;

    private async Task<Update> UpdateAsync(Update? last, CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var account = await scope.ServiceProvider.GetRequiredService<DemoAccount>().GetAsync(cancellationToken);
        var fitatu = scope.ServiceProvider.GetRequiredService<FitatuMeals>();
        var weights = scope.ServiceProvider.GetRequiredService<WeightStore>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var story = new DemoStory(account.GetTimeZone(), clock);

        // Months that have left the story must not stay behind without their watch data.
        await db.EatenDays
            .Where(day => day.AccountId == account.Id && day.Date < story.FirstDay)
            .ExecuteDeleteAsync(cancellationToken);
        await db.Weights
            .Where(weight => weight.AccountId == account.Id && weight.Date < story.FirstDay)
            .ExecuteDeleteAsync(cancellationToken);

        // Older days no longer change. The rest of the month is stored as empty, so that it can be exported.
        var from = last?.Date.AddDays(-DemoGaps.ShownAfterDays) ?? story.FirstDay;
        var to = new YearMonth(story.Today.Year, story.Today.Month).LastDay;
        await fitatu.FetchDaysAsync(account, from, to, cancellationToken);
        await weights.SetAsync(
            account.Id,
            story.GetWeights().Where(weight => weight.Key >= from).ToDictionary(),
            cancellationToken);

        await scope.ServiceProvider.GetRequiredService<RaceStore>().SetDemoRaceAsync(account.Id, story.GetNextRace(), cancellationToken);

        return new Update(story.Today, story.GetNextChange());
    }
}
