using System.Net;
using System.Text;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Integrations.Intervals;
using Xunit;

namespace BodyStack.Server.Tests.Integrations.Intervals;

/// <summary>Answers have the shape described in https://intervals.icu/api/v1/docs, with made-up values.</summary>
public sealed class IntervalsClientTests
{
    private static readonly DateOnly From = new(2026, 5, 1);
    private static readonly DateOnly To = new(2026, 5, 31);

    [Fact]
    public async Task Only_measured_weights_are_read()
    {
        const string answer = """
            [
              {"id":"2026-05-01","weight":74.25,"tempWeight":false},
              {"id":"2026-05-02","weight":74.25,"tempWeight":true},
              {"id":"2026-05-03","weight":73.899},
              {"id":"2026-05-04"},
              {"id":"2026-05-05","weight":null,"tempWeight":false},
              {"id":"2026-05-06","weight":0,"tempWeight":false},
              {"id":"not a date","weight":74},
              {"weight":74},
              "nonsense"
            ]
            """;

        var weights = await Create(_ => StubHttpHandler.Json(answer)).GetWeightsAsync("made-up", From, To, default);

        Assert.Equal(
            new Dictionary<DateOnly, decimal> { [new(2026, 5, 1)] = 74.25m, [new(2026, 5, 3)] = 73.9m },
            weights);
    }

    [Fact]
    public async Task It_asks_once_for_nothing_but_weights_with_the_key_as_a_password()
    {
        HttpRequestMessage? sent = null;
        await Create(request =>
        {
            sent = request;
            return StubHttpHandler.Json("[]");
        }).GetWeightsAsync("made-up", From, To, default);

        Assert.Equal(HttpMethod.Get, sent!.Method);
        Assert.Equal(
            "https://intervals.icu/api/v1/athlete/0/wellness?oldest=2026-05-01&newest=2026-05-31&fields=id,weight,tempWeight",
            sent.RequestUri!.ToString());
        Assert.Equal("Basic", sent.Headers.Authorization!.Scheme);
        Assert.Equal("API_KEY:made-up", Encoding.ASCII.GetString(Convert.FromBase64String(sent.Headers.Authorization.Parameter!)));
        Assert.DoesNotContain("made-up", sent.RequestUri.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task A_refused_key_is_told_apart_from_a_service_that_is_down(HttpStatusCode refused)
    {
        await Assert.ThrowsAsync<ServiceUnauthorizedException>(() => AskAsync(_ => new(refused)));

        var guarded = new HttpResponseMessage(HttpStatusCode.Forbidden) { Headers = { { "cf-mitigated", "challenge" } } };
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => AskAsync(_ => guarded));
    }

    [Theory]
    [InlineData("370", 370)]
    [InlineData(null, 900)]
    public async Task It_waits_as_long_as_it_is_asked_to(string? retryAfter, int seconds)
    {
        var busy = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        if (retryAfter is not null)
        {
            busy.Headers.Add("Retry-After", retryAfter);
        }

        var limit = await Assert.ThrowsAsync<LimitReachedException>(() => AskAsync(_ => busy));

        Assert.Equal(("service_busy", seconds), (limit.ErrorCode, (int)limit.RetryAfter.TotalSeconds));
    }

    [Fact]
    public async Task A_broken_a_redirected_and_a_huge_answer_are_all_a_service_that_is_down()
    {
        Func<HttpResponseMessage>[] answers =
        [
            () => StubHttpHandler.Json("<html>"),
            () => StubHttpHandler.Json("""{"error":"no"}"""),
            () => new(HttpStatusCode.Redirect) { Headers = { Location = new("https://example.com") } },
            () => new(HttpStatusCode.InternalServerError),
            () => StubHttpHandler.Json($"[{new string(' ', 4 * 1024 * 1024)}]"),
            () => throw new TaskCanceledException("too slow"),
        ];

        foreach (var answer in answers)
        {
            await Assert.ThrowsAsync<ServiceUnavailableException>(() => AskAsync(_ => answer()));
        }
    }

    [Fact]
    public void The_key_never_follows_a_redirect()
        => Assert.False(Assert.IsType<SocketsHttpHandler>(IntervalsClient.CreateHandler()).AllowAutoRedirect);

    private static Task AskAsync(Func<HttpRequestMessage, HttpResponseMessage> answer)
        => Create(answer).GetWeightsAsync("made-up", From, To, default);

    private static IntervalsClient Create(Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        var http = new HttpClient(new StubHttpHandler(answer));
        IntervalsClient.Configure(http);
        return new IntervalsClient(http, TimeProvider.System);
    }
}
