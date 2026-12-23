using System.Net;
using System.Text;
using System.Text.Json;
using BodyStack.Server.Api;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class WeightTests(ApiFixture fixture)
{
    private const string All = "/api/weights?from=2026-01-01&to=2026-12-31";

    private readonly BodyStackApi _api = fixture.Api;

    [Fact]
    public async Task A_weight_is_added_changed_and_deleted()
    {
        var client = await _api.SignInNewAccountAsync();

        Assert.Equal(HttpStatusCode.NoContent, await SetAsync(client, "2026-03-02", 74.456));
        Assert.Equal(HttpStatusCode.NoContent, await SetAsync(client, "2026-03-01", 74));
        Assert.Equal("""[{"date":"2026-03-01","kg":74.00,"source":"manual"},{"date":"2026-03-02","kg":74.46,"source":"manual"}]""", await ReadAsync(client));

        await SetAsync(client, "2026-03-01", 73.5);
        await client.SendAsync(HttpMethod.Delete, "/api/weights/2026-03-02");
        await client.SendAsync(HttpMethod.Delete, "/api/weights/2026-03-02");
        Assert.Equal("""[{"date":"2026-03-01","kg":73.50,"source":"manual"}]""", await ReadAsync(client));
    }

    [Theory]
    [InlineData("2026-03-02", 19)]
    [InlineData("2026-03-02", 401)]
    [InlineData("2099-03-02", 74)]
    [InlineData("2026-3-2", 74)]
    public async Task A_weight_that_makes_no_sense_is_refused(string date, double kilograms)
    {
        var client = await _api.SignInNewAccountAsync();

        Assert.Equal(HttpStatusCode.BadRequest, await SetAsync(client, date, kilograms));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(HttpMethod.Put, "/api/weights/2026-03-02", new { })).StatusCode);
        Assert.Equal("[]", await ReadAsync(client));
    }

    [Fact]
    public async Task A_file_adds_and_replaces_weights_and_says_what_it_skipped()
    {
        var client = await _api.SignInNewAccountAsync();
        await SetAsync(client, "2026-03-01", 80);

        var response = await ImportAsync(client, "Data;Waga\n01.03.2026;74,5\n02.03.2026;brak\n03.03.2026;74,1\n");

        Assert.Equal("""{"imported":2,"skipped":1,"skippedLines":[3]}""", await response.Content.ReadAsStringAsync());
        Assert.Equal("""[{"date":"2026-03-01","kg":74.50,"source":"file"},{"date":"2026-03-03","kg":74.10,"source":"file"}]""", await ReadAsync(client));
    }

    [Fact]
    public async Task A_file_without_weights_or_a_huge_one_is_refused()
    {
        var client = await _api.SignInNewAccountAsync();

        var unreadable = await ImportAsync(client, "to nie jest plik z wagą");
        Assert.Equal(HttpStatusCode.BadRequest, unreadable.StatusCode);
        Assert.Equal("weights_unreadable", JsonDocument.Parse(await unreadable.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());

        var huge = await ImportAsync(client, "2026-03-01;74,5\n" + new string(' ', WeightEndpoints.MaxFileBytes));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, huge.StatusCode);
        Assert.Equal("[]", await ReadAsync(client));
    }

    [Fact]
    public async Task A_file_in_pounds_is_refused_already_in_the_preview()
    {
        var client = await _api.SignInNewAccountAsync();
        const string file = "Date,Weight (lbs)\n2026-03-01,165.2\n";

        var preview = await client.SendAsync(HttpMethod.Post, "/api/weights/import/preview", new StringContent(file, Encoding.UTF8, "text/csv"));
        var import = await ImportAsync(client, file);

        foreach (var refused in new[] { preview, import })
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Contains("\"weights_other_unit\"", await refused.Content.ReadAsStringAsync());
        }

        Assert.Equal("[]", await ReadAsync(client));
    }

    [Fact]
    public async Task A_preview_shows_what_was_read_and_stores_nothing()
    {
        var client = await _api.SignInNewAccountAsync();
        await SetAsync(client, "2026-03-01", 80);
        const string file = "date,weight\n2026-03-01,74.5\n2026-03-02,none\n2026-03-03,74.1\n2026-02-01,75\n";

        var preview = await client.SendAsync(HttpMethod.Post, "/api/weights/import/preview", new StringContent(file, Encoding.UTF8, "text/csv"));

        Assert.Equal(
            """{"count":3,"from":"2026-02-01","to":"2026-03-03","lowestKg":74.1,"highestKg":75,"newest":[{"date":"2026-03-03","kg":74.1},{"date":"2026-03-01","kg":74.5},{"date":"2026-02-01","kg":75}],"replaced":1,"skipped":1,"skippedLines":[3]}""",
            await preview.Content.ReadAsStringAsync());
        Assert.Equal("""[{"date":"2026-03-01","kg":80.00,"source":"manual"}]""", await ReadAsync(client));

        var unreadable = await client.SendAsync(HttpMethod.Post, "/api/weights/import/preview", new StringContent("nothing here", Encoding.UTF8, "text/csv"));
        Assert.Contains("weights_unreadable", await unreadable.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Changing_weights_leaves_other_accounts_alone()
    {
        var alice = await _api.SignInNewAccountAsync();
        var bob = await _api.SignInNewAccountAsync();
        await SetAsync(alice, "2026-03-01", 61);
        await SetAsync(bob, "2026-03-01", 82);

        await SetAsync(alice, "2026-03-01", 62);
        await ImportAsync(alice, "2026-03-01;63");
        Assert.Equal("""[{"date":"2026-03-01","kg":82.00,"source":"manual"}]""", await ReadAsync(bob));

        await alice.SendAsync(HttpMethod.Delete, "/api/weights/2026-03-01");
        Assert.Equal("""[{"date":"2026-03-01","kg":82.00,"source":"manual"}]""", await ReadAsync(bob));
    }

    [Fact]
    public async Task The_demo_has_weights_and_refuses_new_ones_before_reading_them()
    {
        var visitor = await _api.OpenDemoAsync();
        var before = await visitor.Http.GetStringAsync("/api/weights");
        Assert.InRange(JsonDocument.Parse(before).RootElement.GetArrayLength(), 270, 350);

        var yesterday = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");
        Assert.Equal(HttpStatusCode.Forbidden, await SetAsync(visitor, yesterday, 99));
        Assert.Equal(HttpStatusCode.Forbidden, (await visitor.SendAsync(HttpMethod.Delete, $"/api/weights/{yesterday}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await ImportAsync(visitor, new string('x', WeightEndpoints.MaxFileBytes + 1))).StatusCode);
        Assert.Equal(before, await visitor.Http.GetStringAsync("/api/weights"));
    }

    private static async Task<HttpStatusCode> SetAsync(TestClient client, string date, double kilograms)
        => (await client.SendAsync(HttpMethod.Put, $"/api/weights/{date}", new { kg = kilograms })).StatusCode;

    private static Task<HttpResponseMessage> ImportAsync(TestClient client, string text)
        => client.SendAsync(HttpMethod.Post, "/api/weights/import", new StringContent(text, Encoding.UTF8, "text/csv"));

    private static Task<string> ReadAsync(TestClient client) => client.Http.GetStringAsync(All);
}
