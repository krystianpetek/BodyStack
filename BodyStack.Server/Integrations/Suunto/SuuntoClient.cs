using System.IO.Compression;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Infrastructure.Http;

namespace BodyStack.Server.Integrations.Suunto;

public sealed class SuuntoClient(HttpClient http, SuuntoParser parser) : ISuuntoClient
{
    private const string ExportUrl = "https://247.sports-tracker.com/v1";
    private const string ApiUrl = "https://api.sports-tracker.com/apiserver/v1";

    /// <summary>
    /// Reading years of samples takes a lot of memory for a moment, so one export is read after another. All of it has
    /// arrived by then, so a slow answer keeps nobody else waiting.
    /// </summary>
    private static readonly SemaphoreSlim Reading = new(1);

    public Task<IReadOnlyList<ActivitySample>> GetActivityAsync(string token, CancellationToken cancellationToken)
        => GetAsync($"{ExportUrl}/activity/export", token, parser.ParseActivityAsync, cancellationToken);

    public Task<IReadOnlyList<SleepSession>> GetSleepAsync(string token, CancellationToken cancellationToken)
        => GetAsync($"{ExportUrl}/sleep/export", token, parser.ParseSleepAsync, cancellationToken);

    public Task<IReadOnlyList<Workout>> GetWorkoutsAsync(string token, CancellationToken cancellationToken)
        => GetAsync($"{ApiUrl}/workouts?limited=true&limit=1000000", token, parser.ParseWorkoutsAsync, cancellationToken);

    public Task<BodyProfile> GetProfileAsync(string token, CancellationToken cancellationToken)
        => GetAsync($"{ApiUrl}/user/settings", token, parser.ParseProfileAsync, cancellationToken);

    private Task<T> GetAsync<T>(
        string url, string token, Func<Stream, CancellationToken, Task<T>> parse, CancellationToken cancellationToken)
        => ServiceCall.RunAsync(
            ConnectionService.Suunto,
            async () => await RetryPolicy.ForReads.ExecuteAsync(
                async ct =>
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, url);
                    request.Headers.Add("sttauthorization", token);

                    using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                    response.EnsureSuccessStatusCode();

                    await using var stream = await OpenAsync(response, ct);
                    await Reading.WaitAsync(ct);
                    try
                    {
                        return await parse(stream, ct);
                    }
                    finally
                    {
                        Reading.Release();
                    }
                },
                cancellationToken),
            cancellationToken);

    /// <summary>Exports can arrive gzipped without a Content-Encoding header, so look at the first bytes.</summary>
    private static async Task<Stream> OpenAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var stream = new MemoryStream(content);
        return content is [0x1F, 0x8B, ..] ? new GZipStream(stream, CompressionMode.Decompress) : stream;
    }
}
