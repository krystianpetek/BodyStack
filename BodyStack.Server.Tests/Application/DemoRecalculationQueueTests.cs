using BodyStack.Server.Application.Days;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Exceptions;
using Xunit;

namespace BodyStack.Server.Tests.Application;

public sealed class DemoRecalculationQueueTests
{
    private readonly DemoRecalculationQueue _queue = new();

    [Fact]
    public async Task A_visitor_can_run_one_recalculation_at_a_time()
    {
        Enqueue("anna");

        AssertRefused("recalculation_running", "anna");
        Enqueue("ben");

        (await DequeueAsync()).Dispose();
        Enqueue("anna");
    }

    [Fact]
    public async Task Only_so_many_can_run_in_total()
    {
        for (var i = 0; i < DemoRecalculationQueue.MaxRunning; i++)
        {
            Enqueue($"visitor {i}");
        }

        AssertRefused("demo_busy", "one more");

        // Being refused must not use up the visitor's own slot.
        (await DequeueAsync()).Dispose();
        Enqueue("one more");
    }

    [Fact]
    public async Task A_visitor_can_start_only_so_many_in_a_while()
    {
        for (var i = 0; i < DemoRecalculationQueue.MaxStartsPerVisitor; i++)
        {
            await RunAsync("anna");
        }

        var refusal = AssertRefused("recalculation_limit", "anna");
        Assert.InRange(refusal.RetryAfter, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(5));
        await RunAsync("ben");
    }

    [Fact]
    public async Task All_visitors_together_can_start_only_so_many_in_a_while()
    {
        var started = 0;
        var refusal = await Assert.ThrowsAsync<LimitReachedException>(async () =>
        {
            while (started < 1000)
            {
                await RunAsync($"visitor {started}");
                started++;
            }
        });

        Assert.Equal("demo_busy", refusal.ErrorCode);
        Assert.Equal(60, started);
    }

    [Fact]
    public async Task One_address_cannot_take_every_place()
    {
        for (var i = 0; i < DemoRecalculationQueue.MaxRunningPerAddress; i++)
        {
            Enqueue($"visitor {i}", "office");
        }

        AssertRefused("demo_busy", "one more", "office");
        Enqueue("somebody else", "home");

        // Being refused must not use up the visitor's own slot.
        (await DequeueAsync()).Dispose();
        Enqueue("one more", "office");
    }

    [Fact]
    public async Task One_address_can_start_only_so_many_in_a_while()
    {
        // Several visitors in one office can each use everything they are allowed.
        const int visitors = DemoRecalculationQueue.MaxStartsPerAddress / DemoRecalculationQueue.MaxStartsPerVisitor;
        Assert.True(visitors >= 5);
        for (var i = 0; i < DemoRecalculationQueue.MaxStartsPerAddress; i++)
        {
            await RunAsync($"visitor {i % visitors}", "office");
        }

        AssertRefused("demo_busy", "one more", "office");
        await RunAsync("somebody else", "home");
    }

    /// <param name="address">Left out when every visitor has their own.</param>
    private void Enqueue(string visitor, string? address = null)
        => _queue.Enqueue(new MonthRecalculation(Guid.Empty, new YearMonth(2026, 5), visitor), address ?? visitor);

    private async Task RunAsync(string visitor, string? address = null)
    {
        Enqueue(visitor, address);
        (await DequeueAsync()).Dispose();
    }

    private async Task<DemoRecalculation> DequeueAsync()
    {
        await foreach (var recalculation in _queue.DequeueAllAsync(default))
        {
            return recalculation;
        }

        throw new InvalidOperationException("The queue was closed.");
    }

    private LimitReachedException AssertRefused(string code, string visitor, string? address = null)
    {
        var refusal = Assert.Throws<LimitReachedException>(() => Enqueue(visitor, address));
        Assert.Equal(code, refusal.ErrorCode);
        return refusal;
    }
}
