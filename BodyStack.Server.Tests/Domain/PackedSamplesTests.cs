using BodyStack.Server.Domain.Watch;
using Xunit;

namespace BodyStack.Server.Tests.Domain;

public sealed class PackedSamplesTests
{
    private static readonly DateTimeOffset Start = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Samples_come_back_exactly_the_same()
    {
        List<ActivitySample> samples =
        [
            new(Start, 0, 0),
            new(Start.AddMinutes(10), 12345 / 4184.0, 512),
            new(Start.AddMinutes(40).AddTicks(7), 1.0 / 3, 1),
            new(Start.AddMinutes(41), -2.5, -7),
            new(Start.AddDays(20), 1e12, int.MaxValue),
        ];

        Assert.Equal(samples, PackedSamples.Unpack(PackedSamples.Pack(samples)));
        Assert.Empty(PackedSamples.Unpack(PackedSamples.Pack([])));
    }

    [Fact]
    public void A_month_of_a_busy_person_takes_a_few_bytes_a_sample()
    {
        var random = new Random(1);
        var samples = Enumerable.Range(0, 30 * 144)
            .Select(i => new ActivitySample(Start.AddMinutes(10 * i), i % 144 < 40 ? 0 : random.Next(90_000) / 4184.0, i % 144 < 40 ? 0 : random.Next(900)))
            .ToList();

        Assert.InRange(PackedSamples.Pack(samples).Length, 1, 5 * samples.Count);
    }

    [Fact]
    public void Bytes_of_another_kind_are_refused()
        => Assert.Throws<InvalidDataException>(() => PackedSamples.Unpack([99, 1, 2, 3]));
}
