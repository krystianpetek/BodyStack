using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class YearTests(ApiFixture fixture) : IDisposable
{
    private readonly BodyStackApi _api = fixture.Api;
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task The_demo_shows_the_last_twelve_months_and_the_same_numbers_as_the_months()
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, new TestClock("2026-12-22 14:01:00 +01:00"));
        var visitor = await api.OpenDemoAsync();

        var year = await visitor.GetJsonAsync("/api/year");
        var days = year.GetProperty("days").EnumerateArray().ToList();

        Assert.Equal(("2026-01-01", "2026-12-31"), (year.GetProperty("from").GetString(), year.GetProperty("to").GetString()));
        Assert.Equal([2025, 2026], year.GetProperty("years").EnumerateArray().Select(y => y.GetInt32()));
        Assert.Equal(356, days.Count);
        Assert.Equal("current", days[^1].GetProperty("state").GetString());

        var summary = year.GetProperty("summary");
        Assert.Equal(355, summary.GetProperty("complete").GetInt32() + summary.GetProperty("gaps").GetInt32());
        Assert.True(summary.GetProperty("longRuns").GetInt32() > 15);
        Assert.Equal(summary.GetProperty("deficit").GetInt32(), days.Count(d => d.GetProperty("balance") is { ValueKind: JsonValueKind.Number } b && b.GetInt32() < 0));

        var month = await visitor.GetJsonAsync("/api/months/2026-05");
        foreach (var name in new[] { "date", "state", "eaten", "burned", "balance" })
        {
            Assert.Equal(
                month.GetProperty("days").EnumerateArray().Select(d => d.GetProperty(name).GetRawText()),
                days.Where(d => d.GetProperty("date").GetString()!.StartsWith("2026-05")).Select(d => d.GetProperty(name).GetRawText()));
        }
    }

    [Fact]
    public async Task Days_before_the_first_data_are_not_gaps()
    {
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, new TestClock("2026-12-22 14:01:00 +01:00"));
        var visitor = await api.OpenDemoAsync();

        var year = await visitor.GetJsonAsync("/api/year?year=2025");

        Assert.Equal("2025-01-01", year.GetProperty("from").GetString());
        Assert.Equal("2025-12-01", year.GetProperty("days")[0].GetProperty("date").GetString());
        Assert.Equal(31, year.GetProperty("days").GetArrayLength());
        Assert.InRange(year.GetProperty("summary").GetProperty("gaps").GetInt32(), 0, 3);
    }

    [Fact]
    public async Task The_demo_moves_on_with_the_clock()
    {
        var clock = new TestClock("2026-12-31 23:59:30 +01:00");
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, clock);
        var visitor = await api.OpenDemoAsync();
        Assert.Equal("2026-01-01", (await visitor.GetJsonAsync("/api/year")).GetProperty("from").GetString());

        clock.SetTo("2027-01-01 00:00:05 +01:00");

        var year = await visitor.GetJsonAsync("/api/year");
        Assert.Equal("2026-02-01", year.GetProperty("from").GetString());
        Assert.Equal("2027-01-01", year.GetProperty("days").EnumerateArray().Last().GetProperty("date").GetString());
    }

    [Fact]
    public async Task An_account_without_data_gets_an_empty_year()
    {
        var client = await _api.SignInNewAccountAsync();

        var year = await client.GetJsonAsync("/api/year");

        Assert.Equal(0, year.GetProperty("days").GetArrayLength());
        Assert.Equal(0, year.GetProperty("years").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, year.GetProperty("summary").GetProperty("averageEaten").ValueKind);
    }

    [Fact]
    public async Task An_account_sees_its_own_years_and_the_newest_meals()
    {
        var client = await _api.SignInConnectedAccountAsync();
        Assert.Equal([2025], (await client.GetJsonAsync("/api/year")).GetProperty("years").EnumerateArray().Select(y => y.GetInt32()));

        Assert.Equal("true", await PendingAsync());
        await client.RecalculateAsync("2025-05");
        Assert.Equal("false", await PendingAsync());

        async Task<string> PendingAsync()
            => (await client.GetJsonAsync("/api/year?year=2025")).GetProperty("days").EnumerateArray()
                .Single(day => day.GetProperty("date").GetString() == "2025-05-12").GetProperty("pending").GetRawText();
    }

    [Theory]
    [InlineData("1999")]
    [InlineData("2098")]
    [InlineData("x")]
    public async Task A_year_that_makes_no_sense_is_refused(string year)
    {
        var client = await _api.SignInNewAccountAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.Http.GetAsync($"/api/year?year={year}")).StatusCode);
    }

    [Fact]
    public async Task Many_visitors_at_once_get_the_year_quickly()
    {
        var visitors = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => _api.OpenDemoAsync()));
        await visitors[0].GetJsonAsync("/api/year");

        var time = Stopwatch.StartNew();
        await Task.WhenAll(visitors.SelectMany(visitor => Enumerable.Range(0, 10).Select(_ => visitor.GetJsonAsync("/api/year"))));

        Assert.InRange(time.Elapsed.TotalSeconds, 0, 5);
    }
}
