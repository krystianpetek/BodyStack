namespace BodyStack.Server.Domain.Watch;

public readonly record struct TimeRange(DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Length => End > Start ? End - Start : TimeSpan.Zero;

    public TimeRange Intersect(TimeRange other)
        => new(Start > other.Start ? Start : other.Start, End < other.End ? End : other.End);

    public bool Overlaps(TimeRange other) => Intersect(other).Length > TimeSpan.Zero;
}
