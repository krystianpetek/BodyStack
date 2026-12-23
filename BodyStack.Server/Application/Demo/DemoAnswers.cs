using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Integrations.Demo;
using Microsoft.Extensions.Caching.Memory;

namespace BodyStack.Server.Application.Demo;

/// <summary>
/// Keeps answers that take a year of data to work out. All visitors of the demo see the same person, so each answer is
/// worked out only when the story has changed, and only one at a time. Other accounts always get what is stored now.
/// </summary>
public sealed class DemoAnswers(AccountLocks locks, IMemoryCache cache, TimeProvider clock)
{
    private sealed record CacheKey(Guid AccountId, object Question);

    private sealed record CacheEntry(DateTimeOffset FreshUntil, object Answer);

    /// <param name="question">
    /// Has to say everything the answer depends on, and be equal for equal questions. There must be only a few possible
    /// ones, because every answer stays in memory.
    /// </param>
    /// <param name="answer">Its result is shared, so nobody may change it.</param>
    public async Task<T> GetAsync<T>(Account account, object question, Func<Task<T>> answer, CancellationToken cancellationToken)
        where T : notnull
    {
        if (!account.IsDemo)
        {
            return await answer();
        }

        var key = new CacheKey(account.Id, question);
        if (Find(key) is { } ready)
        {
            return (T)ready;
        }

        // The others wait for the first one instead of doing the same work.
        using var _ = await locks.AcquireAsync(account.Id, "demo-answers", cancellationToken);
        if (Find(key) is { } readyByNow)
        {
            return (T)readyByNow;
        }

        var now = clock.GetUtcNow();
        var nextMeal = new DemoStory(account.GetTimeZone(), clock).GetNextChange();
        var nextSample = DemoStory.NextSampleAfter(now);
        var freshUntil = nextMeal < nextSample ? nextMeal : nextSample;

        var result = await answer();
        cache.Set(key, new CacheEntry(freshUntil, result), freshUntil - now);
        return result;
    }

    private object? Find(CacheKey key)
        => cache.TryGetValue(key, out CacheEntry? entry) && clock.GetUtcNow() < entry!.FreshUntil ? entry.Answer : null;
}
