using BodyStack.Server.Application.Connections;
using BodyStack.Server.Tests.Domain;
using Microsoft.Extensions.Options;
using Xunit;

namespace BodyStack.Server.Tests.Application;

public sealed class WatchMemoryTests
{
    [Fact]
    public void Too_much_data_pushes_out_whoever_was_away_the_longest_but_never_the_newest()
    {
        // Each of them takes a little more than half a megabyte.
        var data = WatchDataBuilder.Watch(WatchDataBuilder.Samples(WatchDataBuilder.At("2025-01-01 00:00"), WatchDataBuilder.At("2025-04-15 00:00")));
        var known = new KnownWatchData(default, default, default, data);
        Assert.InRange(WatchMemory.EstimateBytes(data), 512 * 1024, 700 * 1024);
        var memory = new WatchMemory(Options.Create(new FetchOptions { WatchMemoryMegabytes = 2 }));
        var people = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToList();

        memory.Keep(people[0], known);
        memory.Keep(people[1], known);
        memory.Keep(people[2], known);
        memory.Find(people[0]);
        memory.Keep(people[3], known);

        Assert.Equal([true, false, true, true], people.Select(id => memory.Find(id) is not null));

        var tight = new WatchMemory(Options.Create(new FetchOptions { WatchMemoryMegabytes = 0 }));
        tight.Keep(people[0], known);
        Assert.NotNull(tight.Find(people[0]));
    }
}
