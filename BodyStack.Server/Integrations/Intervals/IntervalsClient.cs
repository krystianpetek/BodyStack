using System.Net;
using System.Net.Http.Headers;
using System.Text;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;

namespace BodyStack.Server.Integrations.Intervals;

/// <summary>
/// The public API of intervals.icu, https://intervals.icu/api/v1/docs. A failed request is not repeated here: the next
/// opening of the page asks again.
/// </summary>
public sealed class IntervalsClient(HttpClient http, TimeProvider clock) : IIntervalsClient
{
    private const ConnectionService Service = ConnectionService.Intervals;

    /// <summary>Twenty years of daily records with the three fields take about 1 MB.</summary>
    private const int MaxAnswerBytes = 4 * 1024 * 1024;

    /// <summary>For an answer that asks to wait and does not say how long.</summary>
    private static readonly TimeSpan DefaultWait = TimeSpan.FromMinutes(15);

    public static void Configure(HttpClient http)
    {
        http.BaseAddress = new Uri("https://intervals.icu");
        http.Timeout = TimeSpan.FromSeconds(15);
        http.MaxResponseContentBufferSize = MaxAnswerBytes;

        // Requests that do not say what sent them may be taken for an attack.
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("BodyStack", "1.0"));
    }

    /// <summary>The key must not follow a redirect to another address.</summary>
    public static HttpMessageHandler CreateHandler()
        => new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All };

    public Task<IReadOnlyDictionary<DateOnly, decimal>> GetWeightsAsync(
        string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => ServiceCall.RunAsync(
            Service,
            async () =>
            {
                // Athlete 0 is whoever the key belongs to.
                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"/api/v1/athlete/0/wellness?oldest={from:yyyy-MM-dd}&newest={to:yyyy-MM-dd}&fields={IntervalsWeightParser.Fields}");
                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($"API_KEY:{apiKey}")));

                using var response = await http.SendAsync(request, cancellationToken);
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    throw new LimitReachedException("service_busy", WaitOf(response));
                }

                // The guard in front of intervals.icu answers 403 as well, which says nothing about the key.
                if (response.Headers.Contains("cf-mitigated"))
                {
                    throw new ServiceUnavailableException(Service);
                }

                response.EnsureSuccessStatusCode();
                using var answer = await ServiceCall.ReadJsonAsync(response, cancellationToken);
                return IntervalsWeightParser.Parse(answer.RootElement);
            },
            cancellationToken);

    private TimeSpan WaitOf(HttpResponseMessage response)
    {
        var wait = response.Headers.RetryAfter is { } header ? header.Delta ?? (header.Date - clock.GetUtcNow()) : null;
        return wait is { } known && known > TimeSpan.Zero ? known : DefaultWait;
    }
}
