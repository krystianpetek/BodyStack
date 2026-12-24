using System.Net;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Integrations.Fitatu;
using BodyStack.Server.Integrations.Intervals;
using BodyStack.Server.Integrations.Suunto;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>
/// The real app on a real database. Only the Fitatu and Suunto clients of ordinary accounts are replaced. The demo
/// account keeps the clients the app chooses for it.
/// </summary>
public sealed class BodyStackApi(string connectionString, string keysPath, TimeProvider? clock = null) : WebApplicationFactory<Program>
{
    public const string Password = "a long test password";

    public FakeServices FakeServices { get; init; } = new();

    /// <summary>Uses the app's own choice of clients for every account, with <see cref="Network"/> in place of the internet.</summary>
    public bool UseOwnClients { get; init; }

    public BlockedNetwork Network { get; } = new();

    public Action<IServiceCollection>? ConfigureServices { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("DataProtection:KeysPath", keysPath);
        builder.UseSetting("ReverseProxy:TrustedNetworks:0", ReverseProxyTests.TrustedNetwork);
        builder.ConfigureTestServices(services =>
        {
            if (!UseOwnClients)
            {
                services.Replace(ServiceDescriptor.Scoped<IServiceClientFactory>(provider => new FakesForOrdinaryAccounts(
                    ActivatorUtilities.CreateInstance<ServiceClientFactory>(provider), FakeServices)));
            }

            services.ConfigureHttpClientDefaults(http => http.AddHttpMessageHandler(Network.CreateHandler));
            services.Replace(ServiceDescriptor.Singleton(clock ?? TimeProvider.System));
            services.AddSingleton<IStartupFilter, ClientAddressFilter>();
            ConfigureServices?.Invoke(services);
        });
    }

    /// <param name="address">Where the client seems to connect from. Left out, it gets an address of its own.</param>
    public TestClient CreateTestClient(string? address = null) => new(this, address: address);

    public async Task<Account> CreateAccountAsync(string name)
    {
        using var scope = Services.CreateScope();
        var account = new Account { UserName = $"{name}@example.com", Email = $"{name}@example.com" };
        var result = await scope.ServiceProvider.GetRequiredService<UserManager<Account>>().CreateAsync(account, Password);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        return account;
    }

    /// <summary>A new account that is signed in, without connections.</summary>
    public async Task<TestClient> SignInNewAccountAsync(string? name = null)
    {
        name ??= $"user{Guid.NewGuid():N}";
        var account = await CreateAccountAsync(name);
        var client = CreateTestClient();
        client.Name = name;
        client.AccountId = account.Id;
        Assert.Equal(HttpStatusCode.NoContent, (await client.SignInAsync($"{name}@example.com", Password)).StatusCode);
        return client;
    }

    /// <summary>A new account that is signed in and connected to made-up data marked with its name.</summary>
    public async Task<TestClient> SignInConnectedAccountAsync(string? name = null)
    {
        var client = await SignInNewAccountAsync(name);
        await client.ConnectBothAsync();
        return client;
    }

    /// <summary>Waits until nothing is being fetched in the background.</summary>
    public async Task WaitForFetchesAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var fetches = Services.GetRequiredService<BackgroundFetches>();
        while (Enum.GetValues<DataSource>().Any(source => fetches.GetAccountsFetching(source).Count > 0))
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    /// <summary>A visitor who has just opened the demo.</summary>
    public async Task<TestClient> OpenDemoAsync()
    {
        var client = CreateTestClient();
        await client.Http.GetAsync("/api/account");
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(HttpMethod.Post, "/api/demo")).StatusCode);
        return client;
    }

    private sealed class FakesForOrdinaryAccounts(ServiceClientFactory own, FakeServices fakes) : IServiceClientFactory
    {
        public IFitatuClient CreateFitatuClient(Account account) => Choose(account).CreateFitatuClient(account);

        public ISuuntoClient CreateSuuntoClient(Account account) => Choose(account).CreateSuuntoClient(account);

        public IIntervalsClient CreateIntervalsClient(Account account) => Choose(account).CreateIntervalsClient(account);

        private IServiceClientFactory Choose(Account account) => account.IsDemo ? own : fakes;
    }

    /// <summary>Gives every test client its own address, because requests are limited per address.</summary>
    private sealed class ClientAddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, following) =>
            {
                if (IPAddress.TryParse(http.Request.Headers[TestClient.AddressHeader], out var address))
                {
                    http.Connection.RemoteIpAddress = address;
                }

                return following(http);
            });
            next(app);
        };
    }
}
