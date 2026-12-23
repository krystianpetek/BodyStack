using System.Collections.Concurrent;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Integrations.Fitatu;
using BodyStack.Server.Integrations.Intervals;
using BodyStack.Server.Integrations.Suunto;

namespace BodyStack.Server.Tests.Api;

/// <summary>
/// Made-up Fitatu and Suunto. Whoever connects as "alice" gets data marked "alice", and a different amount of energy
/// than anybody else.
/// </summary>
public sealed class FakeServices : IServiceClientFactory
{
    private readonly ConcurrentDictionary<string, bool> _rejected = new();
    private readonly ConcurrentDictionary<string, bool> _down = new();
    private int _refreshes;

    /// <summary>Tokens the services were asked with, by the account they were asked for.</summary>
    public ConcurrentBag<(Guid AccountId, string Token)> UsedTokens { get; } = [];

    public int Refreshes => _refreshes;

    /// <summary>Every day of meals somebody was asked for, in order.</summary>
    public ConcurrentQueue<(string Name, DateOnly Date)> AskedDays { get; } = [];

    /// <summary>The only day the watch recorded anything.</summary>
    public DateOnly WatchDay { get; init; } = new(2025, 5, 12);

    /// <summary>Whether there is a night after <see cref="WatchDay"/> as well.</summary>
    public bool HasSecondNight { get; init; }

    /// <summary>The first day on which a person entered meals. Left out, they always did.</summary>
    public ConcurrentDictionary<string, DateOnly> FirstMeals { get; } = new();

    /// <summary>What a person's product is called. Left out, it is porridge.</summary>
    public ConcurrentDictionary<string, string> Products { get; } = new();

    /// <summary>Weights in intervals.icu by the name of the person. Left out, they have one, on <see cref="WatchDay"/>.</summary>
    public ConcurrentDictionary<string, Dictionary<DateOnly, decimal>> Weights { get; } = new();

    /// <summary>Every range of weights somebody was asked for, in order.</summary>
    public ConcurrentQueue<(string Name, DateOnly From, DateOnly To)> AskedWeights { get; } = [];

    /// <summary>People whom intervals.icu asks to wait, and for how long.</summary>
    public ConcurrentDictionary<string, TimeSpan> Waits { get; } = new();

    public static decimal WeightOf(string name) => 50 + (EnergyOf(name) / 100m);

    public void Reject(string token) => _rejected[token] = true;

    public void TakeDown(string name) => _down[name] = true;

    public void BringBack(string name) => _down.TryRemove(name, out _);

    public static int EnergyOf(string name) => 1000 + (int)(name.Aggregate(17u, (hash, c) => (hash * 31) + c) % 5000);

    public IFitatuClient CreateFitatuClient(Account account) => new Fitatu(this, account.Id);

    public ISuuntoClient CreateSuuntoClient(Account account) => new Suunto(this, account.Id);

    public IIntervalsClient CreateIntervalsClient(Account account) => new Intervals(this, account.Id);

    /// <returns>The name of the person the token belongs to.</returns>
    private string Check(ConnectionService service, Guid accountId, string token)
    {
        UsedTokens.Add((accountId, token));
        if (_rejected.ContainsKey(token))
        {
            throw new ServiceUnauthorizedException(service);
        }

        var name = token.Split('|')[0];
        return _down.ContainsKey(name) ? throw new ServiceUnavailableException(service, new Exception("internal detail")) : name;
    }

    private sealed class Fitatu(FakeServices services, Guid accountId) : IFitatuClient
    {
        public Task<FitatuLogin> LoginAsync(string username, string password, CancellationToken cancellationToken)
            => password == "secret"
                ? Task.FromResult(new FitatuLogin(username, $"{username}|first", $"{username}|refresh"))
                : throw new ServiceUnauthorizedException(ConnectionService.Fitatu);

        public async Task<FitatuLogin> RefreshTokenAsync(string userId, string refreshToken, CancellationToken cancellationToken)
        {
            await Task.Delay(20, cancellationToken);
            var name = services.Check(ConnectionService.Fitatu, accountId, refreshToken);
            Interlocked.Increment(ref services._refreshes);
            return new FitatuLogin(name, $"{name}|second", $"{name}|refresh2");
        }

        public async Task<IReadOnlyList<Meal>> GetMealsAsync(
            string userId, DateOnly date, string token, CancellationToken cancellationToken)
        {
            await Task.Yield();
            var name = services.Check(ConnectionService.Fitatu, accountId, token);
            services.AskedDays.Enqueue((name, date));
            if (services.FirstMeals.TryGetValue(name, out var first) && date < first)
            {
                return [];
            }

            return [new Meal("breakfast", $"Breakfast of {name}", [new(services.Products.GetValueOrDefault(name) ?? $"Porridge of {name}", new(EnergyOf(name), 10, 10, 10, 1, 1, 1))])];
        }
    }

    private sealed class Intervals(FakeServices services, Guid accountId) : IIntervalsClient
    {
        public async Task<IReadOnlyDictionary<DateOnly, decimal>> GetWeightsAsync(
            string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        {
            await Task.Yield();
            var name = services.Check(ConnectionService.Intervals, accountId, apiKey);
            services.AskedWeights.Enqueue((name, from, to));
            if (services.Waits.TryGetValue(name, out var wait))
            {
                throw new LimitReachedException("service_busy", wait);
            }

            var weights = services.Weights.GetValueOrDefault(name) ?? new() { [services.WatchDay] = WeightOf(name) };
            return weights.Where(w => w.Key >= from && w.Key <= to).ToDictionary();
        }
    }

    private sealed class Suunto(FakeServices services, Guid accountId) : ISuuntoClient
    {
        private DateTimeOffset Morning => new(services.WatchDay.ToDateTime(new TimeOnly(6, 0)), TimeSpan.Zero);

        public async Task<IReadOnlyList<ActivitySample>> GetActivityAsync(string token, CancellationToken cancellationToken)
        {
            await Task.Yield();
            var name = services.Check(ConnectionService.Suunto, accountId, token);
            return [new ActivitySample(Morning, EnergyOf(name), EnergyOf(name), 1, 50)];
        }

        public async Task<IReadOnlyList<Workout>> GetWorkoutsAsync(string token, CancellationToken cancellationToken)
        {
            await Task.Yield();
            var name = services.Check(ConnectionService.Suunto, accountId, token);
            return [new Workout($"workout-of-{name}", "running", Morning.AddHours(2), TimeSpan.FromHours(1), 500, 5000, 50, 50, 140, 160, [])];
        }

        public async Task<IReadOnlyList<SleepSession>> GetSleepAsync(string token, CancellationToken cancellationToken)
        {
            await Task.Yield();
            var name = services.Check(ConnectionService.Suunto, accountId, token);
            var night = new SleepSession(Morning.AddHours(-9), TimeSpan.FromSeconds(20000 + EnergyOf(name)), IsNap: false);
            return services.HasSecondNight ? [night, night with { Start = night.Start.AddDays(1) }] : [night];
        }

        public async Task<BodyProfile> GetProfileAsync(string token, CancellationToken cancellationToken)
        {
            await Task.Yield();
            services.Check(ConnectionService.Suunto, accountId, token);
            return new BodyProfile(80, 180, new DateOnly(1990, 1, 1), "MALE");
        }
    }
}
