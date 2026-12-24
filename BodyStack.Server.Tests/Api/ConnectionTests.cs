using System.Net;
using BodyStack.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class ConnectionTests(ApiFixture fixture)
{
    private readonly BodyStackApi _api = fixture.Api;

    [Fact]
    public async Task Each_service_is_connected_and_disconnected_on_its_own()
    {
        var client = await _api.SignInNewAccountAsync();

        await client.ConnectFitatuAsync();
        Assert.Equal(("connected", "disconnected"), await client.GetConnectionsAsync());

        await client.ConnectSuuntoAsync();
        Assert.Equal(("connected", "connected"), await client.GetConnectionsAsync());

        await client.SendAsync(HttpMethod.Delete, "/api/connections/fitatu");
        Assert.Equal(("disconnected", "connected"), await client.GetConnectionsAsync());

        await client.SendAsync(HttpMethod.Delete, "/api/connections/suunto");
        Assert.Equal(("disconnected", "disconnected"), await client.GetConnectionsAsync());
    }

    [Fact]
    public async Task Wrong_sign_in_details_are_refused_and_not_stored()
    {
        var client = await _api.SignInNewAccountAsync();
        _api.FakeServices.Reject("bad-token");

        var fitatu = await client.SendAsync(HttpMethod.Put, "/api/connections/fitatu", new { username = "x", password = "wrong" });
        var suunto = await client.SendAsync(HttpMethod.Put, "/api/connections/suunto", new { token = "bad-token" });

        foreach (var response in new[] { fitatu, suunto })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("connection_rejected", await response.Content.ReadAsStringAsync());
        }

        Assert.Equal(("disconnected", "disconnected"), await client.GetConnectionsAsync());
    }

    [Fact]
    public async Task Tokens_are_stored_encrypted()
    {
        var client = await _api.SignInConnectedAccountAsync();

        using var scope = _api.Services.CreateScope();
        var connections = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Connections
            .Where(c => c.AccountId == client.AccountId)
            .ToListAsync();

        Assert.Equal(2, connections.Count);
        Assert.All(connections, c => Assert.DoesNotContain(client.Name, c.ProtectedToken + c.ProtectedRefreshToken));
    }

    [Fact]
    public async Task An_expired_fitatu_token_is_refreshed_once_even_by_parallel_requests()
    {
        await using var api = NewApi(fixture.NewDatabase(), out var keys);
        var client = await api.SignInConnectedAccountAsync();
        api.FakeServices.Reject($"{client.Name}|first");

        var days = await Task.WhenAll(Enumerable.Range(10, 5).Select(day => client.GetUpToDateAsync($"/api/days/2025-05-{day}")));

        Assert.All(days, day => Assert.Equal(FakeServices.EnergyOf(client.Name), day.GetProperty("eaten").GetProperty("kcal").GetInt32()));
        Assert.Equal(1, api.FakeServices.Refreshes);
        Assert.Equal(("connected", "connected"), await client.GetConnectionsAsync());
        keys.Delete(recursive: true);
    }

    [Fact]
    public async Task When_fitatu_cannot_be_refreshed_the_connection_expires_until_connected_again()
    {
        var client = await _api.SignInConnectedAccountAsync();
        await client.RecalculateAsync("2025-05");
        _api.FakeServices.Reject($"{client.Name}|first");
        _api.FakeServices.Reject($"{client.Name}|refresh");

        await client.GetUpToDateAsync("/api/days/2025-04-12");
        var day = await client.GetUpToDateAsync("/api/days/2025-05-12");

        Assert.Equal(["meals"], day.GetProperty("updates").GetProperty("expired").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(("expired", "connected"), await client.GetConnectionsAsync());
        Assert.Equal("complete", day.GetProperty("state").GetString()); // from the meals fetched earlier
        var recalculate = await client.SendAsync(HttpMethod.Post, "/api/months/2025-05/recalculate");
        Assert.Equal(HttpStatusCode.Conflict, recalculate.StatusCode);
        Assert.Contains("connection_expired", await recalculate.Content.ReadAsStringAsync());

        await client.ConnectFitatuAsync();
        Assert.Equal(("connected", "connected"), await client.GetConnectionsAsync());
    }

    [Fact]
    public async Task An_expired_suunto_token_leaves_fitatu_working()
    {
        var client = await _api.SignInConnectedAccountAsync();
        _api.FakeServices.Reject(client.Name);

        var day = await client.GetUpToDateAsync("/api/days/2025-05-12");

        Assert.Equal(["watch"], day.GetProperty("missing").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(FakeServices.EnergyOf(client.Name), day.GetProperty("eaten").GetProperty("kcal").GetInt32());
        Assert.Equal(("connected", "expired"), await client.GetConnectionsAsync());
    }

    [Fact]
    public async Task Connecting_a_different_fitatu_user_does_not_mix_their_meals()
    {
        var client = await _api.SignInConnectedAccountAsync();
        await client.RecalculateAsync("2025-05");

        client.Name = "someone-else";
        await client.ConnectFitatuAsync();

        var day = (await client.GetJsonAsync("/api/months/2025-05")).GetProperty("days")[0];
        Assert.True(day.GetProperty("pending").GetBoolean());
        Assert.Equal("null", day.GetProperty("eaten").GetRawText());
    }

    [Fact]
    public async Task A_failing_service_is_reported_without_internal_details()
    {
        var client = await _api.SignInConnectedAccountAsync();
        _api.FakeServices.TakeDown(client.Name);

        var day = (await client.GetUpToDateAsync("/api/days/2025-05-12")).GetRawText();
        Assert.Contains("\"failed\":[\"meals\",\"watch\"]", day);
        Assert.DoesNotContain("internal detail", day);

        // A month without any watch data has nothing to show.
        var response = await client.Http.GetAsync("/api/months/2025-05");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("service_unavailable", body);
        Assert.DoesNotContain("internal detail", body);
        Assert.DoesNotContain("Exception", body);
    }

    [Fact]
    public async Task Sign_in_and_connections_survive_a_restart_as_long_as_the_keys_do()
    {
        var database = fixture.NewDatabase();
        TestClient client;
        DirectoryInfo keys;
        await using (var firstRun = NewApi(database, out keys))
        {
            client = await firstRun.SignInConnectedAccountAsync();
        }

        await using (var secondRun = new BodyStackApi(database, keys.FullName))
        {
            var again = client.ReconnectTo(secondRun);
            Assert.Equal(("connected", "connected"), await again.GetConnectionsAsync());
            Assert.Equal("complete", (await again.GetUpToDateAsync("/api/days/2025-05-12")).GetProperty("state").GetString());
        }

        await using (var withoutKeys = NewApi(database, out var newKeys))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.ReconnectTo(withoutKeys).Http.GetAsync("/api/account")).StatusCode);

            var signedIn = withoutKeys.CreateTestClient();
            await signedIn.SignInAsync($"{client.Name}@example.com", BodyStackApi.Password);
            Assert.Equal(("expired", "expired"), await signedIn.GetConnectionsAsync());
            newKeys.Delete(recursive: true);
        }

        keys.Delete(recursive: true);
    }

    private static BodyStackApi NewApi(string database, out DirectoryInfo keys)
    {
        keys = Directory.CreateTempSubdirectory("bodystack-test-keys");
        return new BodyStackApi(database, keys.FullName);
    }
}
