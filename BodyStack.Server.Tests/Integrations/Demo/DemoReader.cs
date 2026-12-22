using System.Collections.Concurrent;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Integrations.Demo;
using BodyStack.Server.Integrations.Suunto;
using Microsoft.Extensions.Logging.Abstractions;

namespace BodyStack.Server.Tests.Integrations.Demo;

/// <summary>Reads the demo through the real parsers and calculations. The same moment is read only once.</summary>
internal static class DemoReader
{
    private static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");
    private static readonly ConcurrentDictionary<string, Lazy<Task<WatchData>>> Watches = new();
    private static readonly ConcurrentDictionary<string, Lazy<Task<IReadOnlyList<Day>>>> Days = new();

    public static Task<WatchData> ReadWatchAsync(string now)
        => Watches.GetOrAdd(now, _ => new(() => LoadWatchAsync(now))).Value;

    public static Task<IReadOnlyList<Day>> ReadDaysAsync(string now)
        => Days.GetOrAdd(now, _ => new(() => LoadDaysAsync(now))).Value;

    private static async Task<WatchData> LoadWatchAsync(string now)
    {
        var client = new DemoSuuntoClient(new DemoStory(Warsaw, new TestClock(now)), new SuuntoParser(NullLogger<SuuntoParser>.Instance));
        return new WatchData(
            await client.GetActivityAsync("", default),
            await client.GetWorkoutsAsync("", default),
            await client.GetSleepAsync("", default),
            await client.GetProfileAsync("", default));
    }

    private static async Task<IReadOnlyList<Day>> LoadDaysAsync(string now)
    {
        var story = new DemoStory(Warsaw, new TestClock(now));
        var client = new DemoFitatuClient(story);
        var watch = await ReadWatchAsync(now);

        var days = new List<Day>();
        for (var date = story.FirstDay; date <= story.Today; date = date.AddDays(1))
        {
            var meals = await client.GetMealsAsync("", date, "", default);
            days.Add(Day.Create(date, story.Now, Warsaw, meals, mealsPending: false, watch));
        }

        return days;
    }
}
