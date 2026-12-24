using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using BodyStack.Server.Api;
using BodyStack.Server.Application.Imports;
using BodyStack.Server.Realtime;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>Behaves like the browser: keeps cookies and copies the CSRF cookie into the header.</summary>
public sealed class TestClient
{
    public const string AddressHeader = "X-Test-Address";

    private static readonly Uri BaseAddress = new("https://localhost");
    private static int _lastAddress;

    private readonly string _address;
    private readonly BodyStackApi _api;
    private readonly CookieContainer _cookies;

    public TestClient(BodyStackApi api, CookieContainer? cookies = null, string? address = null)
    {
        _api = api;
        _cookies = cookies ?? new CookieContainer();
        Http = api.CreateDefaultClient(BaseAddress, new CookieContainerHandler(_cookies));
        _address = address ?? new IPAddress(Interlocked.Increment(ref _lastAddress)).ToString();
        Http.DefaultRequestHeaders.Add(AddressHeader, _address);
    }

    public HttpClient Http { get; }

    /// <summary>Marks this account's made-up data, so it can be recognised in answers.</summary>
    public string Name { get; set; } = "";

    public Guid AccountId { get; set; }

    /// <summary>The same browser, talking to another run of the app.</summary>
    public TestClient ReconnectTo(BodyStackApi api) => new(api, _cookies) { Name = Name, AccountId = AccountId };

    public async Task<HttpResponseMessage> SignInAsync(string email, string password)
    {
        await Http.GetAsync("/api/account");
        return await SendAsync(HttpMethod.Post, "/api/account/sign-in", new { email, password });
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = body as HttpContent ?? (body is null ? null : JsonContent.Create(body)) };
        if (_cookies.GetCookies(BaseAddress)[Csrf.CookieName] is { } token)
        {
            request.Headers.Add(Csrf.HeaderName, token.Value);
        }

        return Http.SendAsync(request);
    }

    public async Task<JsonElement> GetJsonAsync(string url)
    {
        var response = await Http.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{url} answered {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement;
    }

    /// <summary>Opens a page and follows it, as the browser does, until nothing newer is on its way.</summary>
    public async Task<JsonElement> GetUpToDateAsync(string url)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (true)
        {
            var page = await GetJsonAsync(url);
            if (page.ValueKind != JsonValueKind.Object
                || !page.TryGetProperty("updates", out var updates)
                || updates.GetProperty("checking").GetArrayLength() == 0)
            {
                return page;
            }

            await Task.Delay(20, timeout.Token);
        }
    }

    public async Task ConnectBothAsync()
    {
        await ConnectFitatuAsync();
        await ConnectSuuntoAsync();
    }

    public async Task ConnectFitatuAsync()
        => (await SendAsync(HttpMethod.Put, "/api/connections/fitatu", new { username = Name, password = "secret" }))
            .EnsureSuccessStatusCode();

    public async Task ConnectSuuntoAsync()
        => (await SendAsync(HttpMethod.Put, "/api/connections/suunto", new { token = Name })).EnsureSuccessStatusCode();

    /// <summary>Also waits for the part that comes in the background.</summary>
    public async Task ConnectIntervalsAsync()
    {
        (await SendAsync(HttpMethod.Put, "/api/connections/intervals", new { apiKey = Name })).EnsureSuccessStatusCode();
        await _api.WaitForFetchesAsync();
    }

    /// <returns>The status per service, such as "connected".</returns>
    public async Task<(string? Fitatu, string? Suunto)> GetConnectionsAsync()
    {
        var connections = (await GetJsonAsync("/api/connections")).EnumerateArray()
            .ToDictionary(c => c.GetProperty("service").GetString()!, c => c.GetProperty("status").GetString());
        return (connections["fitatu"], connections["suunto"]);
    }

    public async Task RecalculateAsync(string month)
    {
        await using var updates = await ListenAsync();
        Assert.Equal(HttpStatusCode.Accepted, (await SendAsync(HttpMethod.Post, $"/api/months/{month}/recalculate")).StatusCode);
        await updates.WaitUntilFinishedAsync(month);
    }

    /// <summary>Opens the live updates as a page of the given site would.</summary>
    public Task<WebSocket> OpenWebSocketAsync(string origin)
    {
        var client = _api.Server.CreateWebSocketClient();
        client.ConfigureRequest = request =>
        {
            request.Headers.Cookie = _cookies.GetCookieHeader(BaseAddress);
            request.Headers.Origin = origin;
            request.Headers[AddressHeader] = _address;
        };
        return client.ConnectAsync(new UriBuilder(BaseAddress) { Scheme = "wss", Path = MonthHub.Path }.Uri, default);
    }

    public async Task<LiveUpdates> ListenAsync()
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(BaseAddress, MonthHub.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => _api.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.Headers["Cookie"] = _cookies.GetCookieHeader(BaseAddress);
                options.Headers[AddressHeader] = _address;
            })
            .Build();

        var updates = new LiveUpdates(connection);
        await connection.StartAsync();
        return updates;
    }
}

public sealed class LiveUpdates : IAsyncDisposable
{
    private readonly List<MonthProgress> _progress = [];
    private readonly List<HistoryImportView> _history = [];
    private readonly List<FetchEnded> _fetched = [];
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public LiveUpdates(HubConnection connection)
    {
        Connection = connection;
        connection.On<MonthProgress>(nameof(IMonthClient.Progress), progress =>
        {
            lock (_progress)
            {
                _progress.Add(progress);
                _changed.TrySetResult();
                _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        });
        connection.On<HistoryImportView>(nameof(IMonthClient.HistoryProgress), progress =>
        {
            lock (_progress)
            {
                _history.Add(progress);
            }
        });
        connection.On<FetchEnded>(nameof(IMonthClient.Fetched), fetch =>
        {
            lock (_progress)
            {
                _fetched.Add(fetch);
            }
        });
        connection.On<DayReady>(nameof(IMonthClient.DayReady), day =>
        {
            lock (_progress)
            {
                DaysReady.Add(day.Date);
            }
        });
    }

    public HubConnection Connection { get; }

    public List<DateOnly> DaysReady { get; } = [];

    public IReadOnlyList<MonthProgress> Progress
    {
        get
        {
            lock (_progress)
            {
                return _progress.ToList();
            }
        }
    }

    public IReadOnlyList<HistoryImportView> History
    {
        get
        {
            lock (_progress)
            {
                return _history.ToList();
            }
        }
    }

    public IReadOnlyList<FetchEnded> Fetched
    {
        get
        {
            lock (_progress)
            {
                return _fetched.ToList();
            }
        }
    }

    public async Task<MonthProgress> WaitUntilFinishedAsync(string month)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (true)
        {
            Task changed;
            lock (_progress)
            {
                if (_progress.LastOrDefault(p => p.Month == month) is { } last && (last.Error is not null || last.Done == last.Total))
                {
                    return last;
                }

                changed = _changed.Task;
            }

            await changed.WaitAsync(timeout.Token);
        }
    }

    public ValueTask DisposeAsync() => Connection.DisposeAsync();
}
