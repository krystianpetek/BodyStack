using BodyStack.Server.Domain.Days;
using BodyStack.Server.Domain.Watch;
using Xunit;
using static BodyStack.Server.Tests.Domain.WatchDataBuilder;

namespace BodyStack.Server.Tests.Domain.Days;

public sealed class SleepTotalsTests
{
    private static readonly DateOnly Date = new(2025, 5, 12);

    [Fact]
    public void A_nights_sleep_belongs_to_the_day_of_waking_up()
    {
        SleepSession[] sleep =
        [
            new(At("2025-05-11 23:00"), TimeSpan.FromHours(7), IsNap: false),
            new(At("2025-05-12 14:00"), TimeSpan.FromMinutes(30), IsNap: true),
            new(At("2025-05-12 22:30"), TimeSpan.FromHours(8), IsNap: false),
        ];

        Assert.Null(SleepTotals.For(new(2025, 5, 11), Warsaw, sleep));

        var totals = SleepTotals.For(Date, Warsaw, sleep)!;
        Assert.Equal(7 * 3600, totals.NightSeconds);
        Assert.Equal(1800, totals.NapSeconds);
        Assert.Equal(8 * 3600, SleepTotals.For(new(2025, 5, 13), Warsaw, sleep)!.Seconds);
    }

    [Fact]
    public void Stages_and_naps_add_up_to_the_sleep_of_the_day()
    {
        var totals = Totals(
            Night(hours: 7, deep: 90, light: 230, rem: 80, awake: 20),
            new SleepSession(At("2025-05-12 14:00"), TimeSpan.FromMinutes(30), IsNap: true));

        Assert.Equal(
            [
                new(SleepPartKind.Deep, 90),
                new(SleepPartKind.Light, 230),
                new(SleepPartKind.Rem, 80),
                new(SleepPartKind.Awake, 20),
                new(SleepPartKind.Nap, 30),
            ],
            totals.Parts);
        Assert.Equal(450, totals.Minutes);
        Assert.Null(totals.AwakeOutside);
    }

    [Fact]
    public void Time_awake_that_does_not_fit_in_the_night_is_kept_apart()
    {
        var totals = Totals(Night(hours: 7, deep: 100, light: 240, rem: 80, awake: 25));

        Assert.Equal(TimeSpan.FromMinutes(25), totals.AwakeOutside);
        Assert.DoesNotContain(totals.Parts, part => part.Kind == SleepPartKind.Awake);
        Assert.Equal(420, totals.Parts.Sum(part => part.Minutes));
    }

    [Fact]
    public void Time_without_a_stage_is_shown_as_unknown()
    {
        var totals = Totals(Night(hours: 7, deep: 100, light: 200, rem: 80, awake: null));

        Assert.Contains(new SleepPart(SleepPartKind.Unknown, 40), totals.Parts);
        Assert.Equal(420, totals.Parts.Sum(part => part.Minutes));
    }

    [Fact]
    public void Stages_longer_than_the_night_are_not_shown()
    {
        var totals = Totals(Night(hours: 7, deep: 200, light: 240, rem: 80, awake: 10));

        Assert.Equal([new SleepPart(SleepPartKind.Unknown, 420)], totals.Parts);
    }

    [Fact]
    public void A_day_without_sleep_has_no_totals()
    {
        Assert.Null(SleepTotals.For(Date, Warsaw, []));
    }

    private static SleepTotals Totals(params SleepSession[] sleep) => SleepTotals.For(Date, Warsaw, sleep)!;

    private static SleepSession Night(int hours, int deep, int light, int rem, int? awake)
        => new(At("2025-05-11 23:00"), TimeSpan.FromHours(hours), IsNap: false)
        {
            Deep = TimeSpan.FromMinutes(deep),
            Light = TimeSpan.FromMinutes(light),
            Rem = TimeSpan.FromMinutes(rem),
            Awake = awake is { } minutes ? TimeSpan.FromMinutes(minutes) : null,
        };
}
