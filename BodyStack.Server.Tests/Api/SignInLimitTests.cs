using System.Net;
using System.Text.Json;
using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Domain.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BodyStack.Server.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class SignInLimitTests(ApiFixture fixture) : IDisposable
{
    private readonly BodyStackApi _api = fixture.Api;
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");

    public void Dispose() => _keys.Delete(recursive: true);

    [Fact]
    public async Task One_address_can_try_only_so_often()
    {
        var client = _api.CreateTestClient();

        // A different email every time, so only the address can be what is counted.
        var answers = await TryAsync(client, 11, i => $"nobody{i}@example.com");

        Assert.All(answers[..^1], answer => Assert.Equal(HttpStatusCode.Unauthorized, answer));
        Assert.Equal(HttpStatusCode.TooManyRequests, answers[^1]);
    }

    [Fact]
    public async Task Changing_the_address_within_one_ipv6_network_does_not_help()
    {
        var answers = new List<HttpStatusCode>();
        for (var i = 1; i <= 11; i++)
        {
            answers.AddRange(await TryAsync(_api.CreateTestClient($"2001:db8:0:1::{i}"), 1, _ => $"nobody{i}@example.com"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, answers[^1]);
    }

    [Fact]
    public async Task Wrong_passwords_from_elsewhere_never_keep_the_owner_out()
    {
        await _api.CreateAccountAsync("popular");
        const string email = "popular@example.com";

        // More addresses than it takes to use up everything they share.
        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 8; i++)
        {
            answers.AddRange(await TryAsync(_api.CreateTestClient(), 9, _ => email));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, answers[^1]);
        Assert.Equal(
            8 * SignInLimits.OwnAttempts + SignInLimits.SharedAttempts,
            answers.Count(answer => answer == HttpStatusCode.Unauthorized));

        var owner = _api.CreateTestClient();
        Assert.Equal(HttpStatusCode.NoContent, (await owner.SignInAsync(email, BodyStackApi.Password)).StatusCode);
    }

    [Fact]
    public async Task An_email_with_an_account_and_one_without_cannot_be_told_apart()
    {
        var hasher = new CountingHasher();
        await using var api = new BodyStackApi(fixture.NewDatabase(), _keys.FullName)
        {
            ConfigureServices = services => services.Replace(ServiceDescriptor.Scoped<IPasswordHasher<Account>>(_ => hasher)),
        };
        await api.CreateAccountAsync("known");

        var known = await ObserveAsync("known@example.com");
        var unknown = await ObserveAsync("unknown@example.com");

        Assert.Equal(known, unknown);
        Assert.Contains((HttpStatusCode.Unauthorized, 1), known);
        Assert.Contains((HttpStatusCode.TooManyRequests, 0), known);

        // Hashing takes almost all the time of an answer, so the same number of hashes means about the same time.
        async Task<List<(HttpStatusCode Answer, int Hashes)>> ObserveAsync(string email)
        {
            var observed = new List<(HttpStatusCode, int)>();
            for (var address = 0; address < 7; address++)
            {
                var client = api.CreateTestClient();
                for (var i = 0; i < 9; i++)
                {
                    var before = hasher.Count;
                    var answer = (await client.SignInAsync(email, "wrong")).StatusCode;
                    observed.Add((answer, hasher.Count - before));
                }
            }

            return observed;
        }
    }

    [Fact]
    public async Task A_refusal_says_when_to_try_again()
    {
        var client = _api.CreateTestClient();
        await TryAsync(client, 10, _ => "nobody@example.com");

        var refused = await client.SignInAsync("nobody@example.com", "wrong");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.True(refused.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        var problem = JsonDocument.Parse(await refused.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("too_many_attempts", problem.GetProperty("code").GetString());
    }

    private static async Task<List<HttpStatusCode>> TryAsync(TestClient client, int times, Func<int, string> email)
    {
        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < times; i++)
        {
            answers.Add((await client.SignInAsync(email(i), "wrong")).StatusCode);
        }

        return answers;
    }

    private sealed class CountingHasher : IPasswordHasher<Account>
    {
        private readonly PasswordHasher<Account> _hasher = new();

        public int Count { get; private set; }

        public string HashPassword(Account user, string password)
        {
            Count++;
            return _hasher.HashPassword(user, password);
        }

        public PasswordVerificationResult VerifyHashedPassword(Account user, string hashedPassword, string providedPassword)
        {
            Count++;
            return _hasher.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
