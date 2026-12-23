using System.Text.Json;
using BodyStack.Server.Domain.Accounts;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>A connection expires only when Fitatu refuses to renew it.</summary>
[Collection(ApiCollection.Name)]
public sealed class FitatuRenewalTests(ApiFixture fixture) : IDisposable
{
    private readonly BodyStackApi _api = fixture.Api;
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task A_token_is_renewed_shortly_before_it_ends_and_only_once()
    {
        var clock = new TestClock("2036-05-13 12:00:00 +02:00");
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, clock);
        api.FakeServices.TokenEnd = () => clock.GetUtcNow().AddHours(1);
        var client = await api.SignInConnectedAccountAsync();

        clock.SetTo("2036-05-13 12:50:00 +02:00");
        await client.GetUpToDateAsync("/api/days/2036-05-01");
        Assert.Equal(0, api.FakeServices.Refreshes);

        clock.SetTo("2036-05-13 12:57:00 +02:00");
        await Task.WhenAll(Enumerable.Range(2, 5).Select(day => client.GetUpToDateAsync($"/api/days/2036-05-0{day}")));
        Assert.Equal(1, api.FakeServices.Refreshes);
        Assert.Equal(6, api.FakeServices.AskedDays.Count); // none was refused first

        clock.SetTo("2036-05-13 13:40:00 +02:00");
        await client.GetUpToDateAsync("/api/days/2036-05-07");
        Assert.Equal(1, api.FakeServices.Refreshes);
    }

    [Fact]
    public async Task When_renewing_early_is_refused_the_present_token_is_used_until_it_ends()
    {
        var clock = new TestClock("2036-05-13 12:00:00 +02:00");
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName, clock);
        api.FakeServices.TokenEnd = () => clock.GetUtcNow().AddHours(1);
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.Reject($"{client.Name}|refresh");

        clock.SetTo("2036-05-13 12:57:00 +02:00");
        var day = await client.GetUpToDateAsync("/api/days/2036-05-01");

        Assert.Equal(JsonValueKind.Object, day.GetProperty("eaten").ValueKind);
        Assert.Equal("connected", (await client.GetConnectionsAsync()).Fitatu);
    }

    [Fact]
    public async Task A_refusal_right_after_renewing_does_not_expire_the_connection()
    {
        var client = await _api.SignInConnectedAccountAsync();
        _api.FakeServices.Reject($"{client.Name}|first");
        _api.FakeServices.Reject($"{client.Name}|second");

        var day = await client.GetUpToDateAsync("/api/days/2025-05-12");

        Assert.Equal("meals", day.GetProperty("updates").GetProperty("failed")[0].GetString());
        Assert.Equal("connected", (await client.GetConnectionsAsync()).Fitatu);
    }

    [Fact]
    public async Task A_renewal_that_gets_no_answer_does_not_expire_the_connection()
    {
        var client = await _api.SignInConnectedAccountAsync();
        _api.FakeServices.Reject($"{client.Name}|first");
        _api.FakeServices.TakeDown(client.Name);

        await client.GetUpToDateAsync("/api/days/2025-05-12");
        Assert.Equal("connected", (await client.GetConnectionsAsync()).Fitatu);

        _api.FakeServices.BringBack(client.Name);
        await client.SendAsync(HttpMethod.Post, "/api/connections/retry");
        var day = await client.GetUpToDateAsync("/api/days/2025-05-12");
        Assert.Equal(JsonValueKind.Object, day.GetProperty("eaten").ValueKind);
    }
}
