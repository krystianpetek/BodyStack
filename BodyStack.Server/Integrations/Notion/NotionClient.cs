using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace BodyStack.Server.Integrations.Notion;

public sealed class NotionClient : INotionClient
{
    private readonly HttpClient _httpClient;
    private readonly NotionOptions _options;
    private readonly ILogger<NotionClient> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = false
    };

    public NotionClient(HttpClient httpClient, IOptions<NotionOptions> options, ILogger<NotionClient> logger)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri("https://api.notion.com/v1/", UriKind.Absolute);
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ApiKey);
        _httpClient.DefaultRequestHeaders.Add("Notion-Version", "2022-06-28");
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string?> FindPageByDateAsync(string date, CancellationToken cancellationToken = default)
    {
        var filter = new
        {
            property = "Date",
            date = new { equals = date }
        };

        var body = new { filter };
        var json = JsonSerializer.Serialize(body, JsonOptions);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"databases/{_options.DatabaseId}/query")
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        var results = doc.RootElement.GetProperty("results");
        if (results.GetArrayLength() == 0) return null;

        var pageId = results[0].GetProperty("id").GetString();
        return pageId;
    }

    public async Task<string> CreatePageAsync(string date, int? steps, decimal? calories, double? burned, double? sleepNightHours, CancellationToken cancellationToken = default)
    {
        var properties = BuildProperties(date, steps, calories, burned, sleepNightHours);

        var body = new
        {
            parent = new { database_id = _options.DatabaseId },
            properties
        };

        var json = JsonSerializer.Serialize(body, JsonOptions);

        using var request = new HttpRequestMessage(HttpMethod.Post, "pages")
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        return doc.RootElement.GetProperty("id").GetString()!;
    }

    public async Task UpdatePageAsync(string pageId, int? steps, decimal? calories, double? burned, double? sleepNightHours, CancellationToken cancellationToken = default)
    {
        var properties = BuildProperties(null, steps, calories, burned, sleepNightHours);

        var json = JsonSerializer.Serialize(new { properties }, JsonOptions);

        using var request = new HttpRequestMessage(HttpMethod.Patch, $"pages/{pageId}")
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static Dictionary<string, object> BuildProperties(string? date, int? steps, decimal? calories, double? burned, double? sleepNightHours)
    {
        var props = new Dictionary<string, object>();

        if (date is not null)
        {
            props["Date"] = new
            {
                title = new[]
                {
                    new { text = new { content = date } }
                }
            };
        }

        if (steps.HasValue)
        {
            props["Steps"] = new { number = steps.Value };
        }

        if (calories.HasValue)
        {
            props["Calories"] = new { number = (double)calories.Value };
        }

        if (burned.HasValue)
        {
            props["Burned"] = new { number = burned.Value };
        }

        if (sleepNightHours.HasValue)
        {
            props["Sleep Night"] = new { number = sleepNightHours.Value };
        }

        return props;
    }
}