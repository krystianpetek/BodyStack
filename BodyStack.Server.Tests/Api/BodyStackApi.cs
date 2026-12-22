using System.Net;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>The real app on a real database. Only the Fitatu and Suunto clients are replaced.</summary>
public sealed class BodyStackApi(string connectionString, string keysPath) : WebApplicationFactory<Program>
{
    public const string Password = "a long test password";

    public FakeServices FakeServices { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("DataProtection:KeysPath", keysPath);
        builder.UseSetting("ReverseProxy:TrustedNetworks:0", ReverseProxyTests.TrustedNetwork);
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IServiceClientFactory>(FakeServices));
            services.AddSingleton<IStartupFilter, ClientAddressFilter>();
        });
    }

    public TestClient CreateTestClient() => new(this);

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

    /// <summary>Gives every test client its own address, because sign-in is rate limited per address.</summary>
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
