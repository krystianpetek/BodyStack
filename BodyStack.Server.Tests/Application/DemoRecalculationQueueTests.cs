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
        var refusal = await Assert.ThrowsAsync<DemoLimitException>(async () =>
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

    private void Enqueue(string visitor) => _queue.Enqueue(new MonthRecalculation(Guid.Empty, new YearMonth(2026, 5), visitor));

    private async Task RunAsync(string visitor)
    {
        Enqueue(visitor);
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

    private DemoLimitException AssertRefused(string code, string visitor)
    {
        var refusal = Assert.Throws<DemoLimitException>(() => Enqueue(visitor));
        Assert.Equal(code, refusal.ErrorCode);
        return refusal;
    }
}
