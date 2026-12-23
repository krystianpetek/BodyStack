using System.Collections.Concurrent;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Intervals;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Integrations.Fitatu;
using BodyStack.Server.Integrations.Intervals;
using BodyStack.Server.Integrations.Suunto;

namespace BodyStack.Server.Tests.Api;

/// <summary>
/// Made-up Fitatu, Suunto and intervals.icu. Whoever connects as "alice" gets data marked "alice", and a different amount of energy
/// than anybody else.
/// </summary>
public sealed class FakeServices : IServiceClientFactory
{
    private readonly ConcurrentDictionary<string, bool> _rejected = new();
    private readonly ConcurrentDictionary<string, bool> _down = new();
    private readonly ConcurrentDictionary<object, TaskCompletionSource> _held = new();
    private readonly ConcurrentDictionary<string, string> _names = new();
    private int _issued;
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

    /// <summary>Whether the watch recorded something on the morning after <see cref="WatchDay"/> as well.</summary>
    public bool HasSecondMorning { get; init; }

    /// <summary>The first day on which a person entered meals. Left out, they always did.</summary>
    public ConcurrentDictionary<string, DateOnly> FirstMeals { get; } = new();

    /// <summary>What a person's product is called. Left out, it is porridge.</summary>
    public ConcurrentDictionary<string, string> Products { get; } = new();

    /// <summary>Weights in intervals.icu by the name of the person. Left out, they have one, on <see cref="WatchDay"/>.</summary>
    public ConcurrentDictionary<string, Dictionary<DateOnly, decimal>> Weights { get; } = new();

    /// <summary>What intervals.icu says about days by the name of the person. Left out, it knows only weights.</summary>
    public ConcurrentDictionary<string, List<IntervalsDay>> OtherDays { get; } = new();

    /// <summary>Workouts in intervals.icu by the name of the person.</summary>
    public ConcurrentDictionary<string, List<IntervalsWorkout>> OtherWorkouts { get; } = new();

    /// <summary>Races in the calendar of intervals.icu by the name of the person.</summary>
    public ConcurrentDictionary<string, List<PlannedRace>> PlannedRaces { get; } = new();

    /// <summary>Kinds of data that intervals.icu refuses to everybody.</summary>
    public ConcurrentDictionary<IntervalsKind, bool> RefusedKinds { get; } = new();

    /// <summary>Every range of weights somebody was asked for, in order.</summary>
    public ConcurrentQueue<(string Name, DateOnly From, DateOnly To)> AskedWeights { get; } = [];

    /// <summary>People whom intervals.icu asks to wait, and for how long.</summary>
    public ConcurrentDictionary<string, TimeSpan> Waits { get; } = new();

    public static decimal WeightOf(string name) => 50 + (EnergyOf(name) / 100m);

    public void Reject(string token) => _rejected[token] = true;

    public void TakeDown(string name) => _down[name] = true;

    public void BringBack(string name) => _down.TryRemove(name, out _);

    /// <summary>Left out, the tokens do not say when they end.</summary>
    public Func<DateTimeOffset>? TokenEnd { get; set; }

    /// <summary>Makes a service keep a person waiting until it is let go.</summary>
    public void Hold(string name, ConnectionService service) => _held[(name, service)] = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Makes Fitatu keep everybody waiting who asks for this day.</summary>
    public void Hold(DateOnly date) => _held[date] = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void LetGo(string name, ConnectionService service) => LetGo((object)(name, service));

    public void LetGo(DateOnly date) => LetGo((object)date);

    public int CountCalls(ConnectionService service, string name) => Calls.Count(call => call == (service, name));

    public ConcurrentQueue<(ConnectionService Service, string Name)> Calls { get; } = [];

    private void LetGo(object held)
    {
        if (_held.TryRemove(held, out var wait))
        {
            wait.SetResult();
        }
    }

    private Task WaitAsync(object held, CancellationToken cancellationToken)
        => _held.TryGetValue(held, out var wait) ? wait.Task.WaitAsync(cancellationToken) : Task.CompletedTask;

    private string NewToken(string name, string kind)
    {
        if (TokenEnd is null)
        {
            return $"{name}|{kind}";
        }

        var token = Jwt.Create(new { id = name, exp = TokenEnd().ToUnixTimeSeconds(), jti = Interlocked.Increment(ref _issued).ToString() });
        _names[token] = name;
        return token;
    }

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

        var name = _names.GetValueOrDefault(token) ?? token.Split('|')[0];
        Calls.Enqueue((service, name));
        return _down.ContainsKey(name) ? throw new ServiceUnavailableException(service, new Exception("internal detail")) : name;
    }

    private sealed class Fitatu(FakeServices services, Guid accountId) : IFitatuClient
    {
        public Task<FitatuLogin> LoginAsync(string username, string password, CancellationToken cancellationToken)
            => password == "secret"
                ? Task.FromResult(new FitatuLogin(username, services.NewToken(username, "first"), $"{username}|refresh"))
                : throw new ServiceUnauthorizedException(ConnectionService.Fitatu);

        public async Task<FitatuLogin> RefreshTokenAsync(string userId, string refreshToken, CancellationToken cancellationToken)
        {
            await Task.Delay(20, cancellationToken);
            var name = services.Check(ConnectionService.Fitatu, accountId, refreshToken);
            Interlocked.Increment(ref services._refreshes);
            return new FitatuLogin(name, services.NewToken(name, "second"), $"{name}|refresh2");
        }

        public async Task<IReadOnlyList<Meal>> GetMealsAsync(
            string userId, DateOnly date, string token, CancellationToken cancellationToken)
        {
            await Task.Yield();
            var name = services.Check(ConnectionService.Fitatu, accountId, token);
            services.AskedDays.Enqueue((name, date));
            await services.WaitAsync((name, ConnectionService.Fitatu), cancellationToken);
            await services.WaitAsync(date, cancellationToken);
            if (services.FirstMeals.TryGetValue(name, out var first) && date < first)
            {
                return [];
            }

            return [new Meal("breakfast", $"Breakfast of {name}", [new(services.Products.GetValueOrDefault(name) ?? $"Porridge of {name}", new(EnergyOf(name), 10, 10, 10, 1, 1, 1))])];
        }
    }

    private sealed class Intervals(FakeServices services, Guid accountId) : IIntervalsClient
    {
        public async Task<IReadOnlyList<IntervalsWellness>> GetWellnessAsync(
            string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        {
            await Task.Yield();
            var name = services.Check(ConnectionService.Intervals, accountId, apiKey);
            await services.WaitAsync((name, ConnectionService.Intervals), cancellationToken);
            services.AskedWeights.Enqueue((name, from, to));
            if (services.Waits.TryGetValue(name, out var wait))
            {
                throw new LimitReachedException("service_busy", wait);
            }

            var weights = services.Weights.GetValueOrDefault(name) ?? new() { [services.WatchDay] = WeightOf(name) };
            var days = (services.OtherDays.GetValueOrDefault(name) ?? []).ToDictionary(day => day.Date);
            return weights.Keys.Union(days.Keys).Where(date => date >= from && date <= to)
                .Select(date => new IntervalsWellness(
                    days.GetValueOrDefault(date) ?? new IntervalsDay { Date = date }, weights.TryGetValue(date, out var kilograms) ? kilograms : null))
                .ToList();
        }

        public Task<IReadOnlyList<IntervalsWorkout>> GetWorkoutsAsync(
            string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken)
            => GetAsync(IntervalsKind.Workouts, services.OtherWorkouts, apiKey);

        public Task<IReadOnlyList<PlannedRace>> GetRacesAsync(
            string apiKey, DateOnly from, DateOnly to, CancellationToken cancellationToken)
            => GetAsync(IntervalsKind.Races, services.PlannedRaces, apiKey);

        private async Task<IReadOnlyList<T>> GetAsync<T>(IntervalsKind kind, ConcurrentDictionary<string, List<T>> all, string apiKey)
        {
            await Task.Yield();
            var name = services.Check(ConnectionService.Intervals, accountId, apiKey);
            return services.RefusedKinds.ContainsKey(kind)
                ? throw new ServiceUnauthorizedException(ConnectionService.Intervals)
                : all.GetValueOrDefault(name) ?? [];
        }
    }

    private sealed class Suunto(FakeServices services, Guid accountId) : ISuuntoClient
    {
        private DateTimeOffset Morning => new(services.WatchDay.ToDateTime(new TimeOnly(6, 0)), TimeSpan.Zero);

        public async Task<IReadOnlyList<ActivitySample>> GetActivityAsync(string token, CancellationToken cancellationToken)
        {
            await Task.Yield();
            var name = services.Check(ConnectionService.Suunto, accountId, token);
            await services.WaitAsync((name, ConnectionService.Suunto), cancellationToken);
            var sample = new ActivitySample(Morning, EnergyOf(name), EnergyOf(name));
            return services.HasSecondMorning ? [sample, sample with { Start = Morning.AddDays(1) }] : [sample];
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
