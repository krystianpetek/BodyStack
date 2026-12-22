using System.Globalization;

namespace BodyStack.Server.Tests;

/// <summary>A clock that can be set to any time in Warsaw, and runs on from there.</summary>
public sealed class TestClock : TimeProvider
{
    private TimeSpan _shift;

    /// <param name="time">Written as "2026-03-29 08:00:00 +02:00".</param>
    public TestClock(string time) => SetTo(time);

    public void SetTo(string time)
        => _shift = DateTimeOffset.ParseExact(time, "yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture) - System.GetUtcNow();

    public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + _shift;
}
