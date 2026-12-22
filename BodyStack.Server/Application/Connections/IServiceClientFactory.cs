using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Integrations.Demo;
using BodyStack.Server.Integrations.Fitatu;
using BodyStack.Server.Integrations.Intervals;
using BodyStack.Server.Integrations.Suunto;

namespace BodyStack.Server.Application.Connections;

/// <summary>Chooses, per account, which clients its connections use.</summary>
public interface IServiceClientFactory
{
    IFitatuClient CreateFitatuClient(Account account);

    ISuuntoClient CreateSuuntoClient(Account account);

    IIntervalsClient CreateIntervalsClient(Account account);
}

/// <summary>Gives the demo account made-up data and every other account the real services (ADR 0002).</summary>
public sealed class ServiceClientFactory(IServiceProvider services, SuuntoParser suuntoParser, TimeProvider clock) : IServiceClientFactory
{
    public IFitatuClient CreateFitatuClient(Account account)
        => account.IsDemo
            ? new DemoFitatuClient(new DemoStory(account.GetTimeZone(), clock))
            : services.GetRequiredService<FitatuClient>();

    public ISuuntoClient CreateSuuntoClient(Account account)
        => account.IsDemo
            ? new DemoSuuntoClient(new DemoStory(account.GetTimeZone(), clock), suuntoParser)
            : services.GetRequiredService<SuuntoClient>();

    public IIntervalsClient CreateIntervalsClient(Account account)
        => account.IsDemo
            ? new DemoIntervalsClient(new DemoStory(account.GetTimeZone(), clock))
            : services.GetRequiredService<IntervalsClient>();
}
