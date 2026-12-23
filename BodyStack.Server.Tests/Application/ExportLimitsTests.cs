using BodyStack.Server.Application.Limits;
using BodyStack.Server.Domain.Exceptions;
using Xunit;

namespace BodyStack.Server.Tests.Application;

public sealed class ExportLimitsTests
{
    private readonly ExportLimits _limits = new();

    [Fact]
    public async Task One_address_leaves_room_for_others()
    {
        var running = await StartAsync("demo", "office", RunningLimits.MaxRunningPerAddress);

        var next = WaitAsync("demo", "office");
        Assert.False(next.IsCompleted);
        (await WaitAsync("demo", "home").WaitAsync(TimeSpan.FromSeconds(5))).Dispose();

        running[0].Dispose();
        (await next.WaitAsync(TimeSpan.FromSeconds(5))).Dispose();
    }

    [Fact]
    public async Task A_busy_demo_does_not_keep_a_real_account_waiting()
    {
        for (var i = 0; i < RunningLimits.MaxRunningPerAccount; i++)
        {
            await StartAsync("demo", $"visitor {i}", 1);
        }

        Assert.False(WaitAsync("demo", "one more").IsCompleted);
        (await WaitAsync("owner", "home").WaitAsync(TimeSpan.FromSeconds(5))).Dispose();
    }

    [Fact]
    public async Task Too_many_waiting_exports_are_refused()
    {
        await StartAsync("demo", "office", RunningLimits.MaxRunningPerAddress);
        for (var i = 0; i < ExportLimits.MaxWaiting; i++)
        {
            Assert.False(WaitAsync("demo", "office").IsCompleted);
        }

        var refusal = await Assert.ThrowsAsync<LimitReachedException>(() => WaitAsync("demo", "office"));
        Assert.Equal("exports_busy", refusal.ErrorCode);
    }

    [Fact]
    public async Task Many_more_may_wait_for_an_answer_than_for_an_export()
    {
        using var answers = new AnswerLimits();
        for (var i = 0; i < RunningLimits.MaxRunningPerAddress + AnswerLimits.MaxWaiting; i++)
        {
            _ = answers.WaitAsync("demo", "office", default);
        }

        await Assert.ThrowsAsync<LimitReachedException>(() => answers.WaitAsync("demo", "office", default));
        (await answers.WaitAsync("demo", "home", default).WaitAsync(TimeSpan.FromSeconds(5))).Dispose();
    }

    private Task<IDisposable> WaitAsync(string account, string address) => _limits.WaitAsync(account, address, default);

    private async Task<List<IDisposable>> StartAsync(string account, string address, int count)
    {
        var running = new List<IDisposable>();
        for (var i = 0; i < count; i++)
        {
            running.Add(await WaitAsync(account, address).WaitAsync(TimeSpan.FromSeconds(5)));
        }

        return running;
    }
}
