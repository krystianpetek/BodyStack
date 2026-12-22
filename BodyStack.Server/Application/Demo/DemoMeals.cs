using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Integrations.Demo;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Demo;

/// <summary>
/// Keeps every month of the demo calculated, so visitors never have to. Runs before the server starts to answer, and
/// again on the first request after a meal or midnight has changed the story.
/// </summary>
public sealed class DemoMeals(IServiceScopeFactory scopes, TimeProvider clock) : IDisposable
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
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var story = new DemoStory(account.GetTimeZone(), clock);

        // Months that have left the story must not stay behind without their watch data.
        await db.EatenDays
            .Where(day => day.AccountId == account.Id && day.Date < story.FirstDay)
            .ExecuteDeleteAsync(cancellationToken);

        // Older days no longer change. The rest of the month is stored as empty, so that it can be exported.
        var from = last?.Date.AddDays(-DemoGaps.ShownAfterDays) ?? story.FirstDay;
        var to = new YearMonth(story.Today.Year, story.Today.Month).LastDay;
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            await fitatu.FetchDayAsync(account, date, cancellationToken);
        }

        return new Update(story.Today, story.GetNextMealChange());
    }
}
