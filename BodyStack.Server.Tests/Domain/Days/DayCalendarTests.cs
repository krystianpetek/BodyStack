using BodyStack.Server.Domain.Days;
using Xunit;
using static BodyStack.Server.Tests.Domain.WatchDataBuilder;

namespace BodyStack.Server.Tests.Domain.Days;

public sealed class DayCalendarTests
{
    [Theory]
    [InlineData("2025-05-12", 24)]
    [InlineData("2025-03-30", 23)] // clocks go forward
    [InlineData("2025-10-26", 25)] // clocks go back
    public void A_day_lasts_as_long_as_the_clocks_say(string date, int hours)
    {
        Assert.Equal(TimeSpan.FromHours(hours), DayCalendar.RangeOf(DateOnly.Parse(date), Warsaw).Length);
    }

    [Theory]
    [InlineData("2025-05-11T21:59:59Z", "2025-05-11")]
    [InlineData("2025-05-11T22:00:00Z", "2025-05-12")] // midnight in Warsaw in summer
    [InlineData("2025-01-11T22:59:59Z", "2025-01-11")]
    [InlineData("2025-01-11T23:00:00Z", "2025-01-12")] // midnight in Warsaw in winter
    public void The_date_follows_the_persons_time_zone(string moment, string date)
    {
        Assert.Equal(DateOnly.Parse(date), DayCalendar.DateOf(DateTimeOffset.Parse(moment), Warsaw));
    }

    [Fact]
    public void Days_follow_each_other_without_gaps_even_when_midnight_does_not_exist()
    {
        // In Chile the clocks go forward at midnight.
        var santiago = TimeZoneInfo.FindSystemTimeZoneById("America/Santiago");
        for (var date = new DateOnly(2025, 1, 1); date.Year == 2025; date = date.AddDays(1))
        {
            Assert.Equal(DayCalendar.RangeOf(date, santiago).End, DayCalendar.RangeOf(date.AddDays(1), santiago).Start);
            Assert.InRange(DayCalendar.RangeOf(date, santiago).Length.TotalHours, 23, 25);
        }
    }
}
