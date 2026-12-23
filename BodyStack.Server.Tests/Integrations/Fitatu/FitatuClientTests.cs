using System.Net;
using System.Text;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Integrations.Fitatu;
using BodyStack.Server.Security;
using Microsoft.Extensions.Options;
using Xunit;

namespace BodyStack.Server.Tests.Integrations.Fitatu;

public sealed class FitatuClientTests
{
    private const string DayJson = """
        {
          "dietPlan": {
            "breakfast": {
              "mealName": "Śniadanie",
              "items": [
                { "name": "Owsianka", "energy": 100, "protein": 10, "fat": 1, "carbohydrate": 20, "eaten": true },
                { "name": "Kawa", "energy": 50.5, "protein": 5, "fat": 2, "carbohydrate": 3, "fiber": null, "eaten": false }
              ]
            },
            "midnight_snack": { "items": [ { "name": "Jabłko", "energy": "52", "sugars": 10.4 } ] },
            "lunch": { "mealName": "Obiad", "items": [] }
          }
        }
        """;

    [Fact]
    public async Task Every_entry_counts_whether_or_not_it_is_marked_as_eaten()
    {
        var meals = await CreateClient(_ => StubHttpHandler.Json(DayJson)).GetMealsAsync("7", new(2025, 5, 12), "token", default);

        Assert.Equal(["breakfast", "midnight_snack", "lunch"], meals.Select(m => m.Key));
        Assert.Equal("Śniadanie", meals[0].Name);
        Assert.Equal(new Nutrients(150.5m, 15, 3, 23, 0, 0, 0), meals[0].GetTotals());
        Assert.Equal(52, meals[1].GetTotals().Energy);
    }

    [Fact]
    public async Task Characters_that_the_database_cannot_store_are_left_out_of_names()
    {
        const string json = """{"dietPlan":{"lu\u0000nch":{"mealName":"Ob\u0000iad","items":[{"name":"Zu\u0000pa","energy":100}]},"sn\u0000ack":{"items":[]}}}""";

        var meals = await CreateClient(_ => StubHttpHandler.Json(json)).GetMealsAsync("7", new(2025, 5, 12), "token", default);

        Assert.Equal([("lunch", "Obiad"), ("snack", "snack")], meals.Select(m => (m.Key, m.Name)));
        Assert.Equal("Zupa", meals[0].Items[0].Name);
    }

    [Fact]
    public async Task Refreshing_sends_the_user_and_refresh_token_once()
    {
        var newToken = "e30." + Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"id":"7"}""")).TrimEnd('=') + ".x";
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json($$"""{"token":"{{newToken}}","refresh_token":"new-refresh"}"""));

        var login = await CreateClient(handler).RefreshTokenAsync("7", "old-refresh", default);

        Assert.Equal(new FitatuLogin("7", newToken, "new-refresh"), login);
        Assert.Equal(["POST /api/token/refresh _user_id=7&refresh_token=old-refresh"], handler.Requests);
    }

    [Fact]
    public async Task A_rejected_token_is_told_apart_from_other_failures()
    {
        await Assert.ThrowsAsync<ServiceUnauthorizedException>(
            () => CreateClient(_ => new(HttpStatusCode.Unauthorized)).GetMealsAsync("7", new(2025, 5, 12), "token", default));
        await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => CreateClient(_ => new(HttpStatusCode.NotFound)).GetMealsAsync("7", new(2025, 5, 12), "token", default));
        await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => CreateClient(_ => StubHttpHandler.Json("[]")).LoginAsync("a", "b", default));
    }

    [Fact]
    public async Task A_guard_that_turns_a_request_away_says_nothing_about_the_token()
    {
        var client = CreateClient(_ => new(HttpStatusCode.Forbidden));

        await Assert.ThrowsAsync<ServiceUnavailableException>(() => client.GetMealsAsync("7", new(2025, 5, 12), "token", default));
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => client.RefreshTokenAsync("7", "refresh", default));
        await Assert.ThrowsAsync<ServiceUnauthorizedException>(() => client.LoginAsync("a", "b", default));
    }

    [Fact]
    public async Task The_present_refresh_token_stays_when_the_answer_brings_no_other()
    {
        var token = Jwt.Create(new { id = "7" });

        var login = await CreateClient(_ => StubHttpHandler.Json($$"""{"token":"{{token}}"}""")).RefreshTokenAsync("7", "present", default);

        Assert.Equal("present", login.RefreshToken);
    }

    private static FitatuClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> answer)
        => CreateClient(new StubHttpHandler(answer));

    private static FitatuClient CreateClient(StubHttpHandler handler)
        => new(
            new HttpClient(handler) { BaseAddress = new Uri("https://fitatu.test") },
            Options.Create(new FitatuOptions { BaseUrl = "https://fitatu.test", ApiKey = "key" }),
            new JwtParser());
}
