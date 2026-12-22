using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Integrations.Fitatu;
using BodyStack.Server.Integrations.Suunto;

namespace BodyStack.Server.Application.Connections;

/// <summary>Chooses, per account, which clients its connections use. The demo will plug in here (ADR 0002).</summary>
public interface IServiceClientFactory
{
    IFitatuClient CreateFitatuClient(Account account);

    ISuuntoClient CreateSuuntoClient(Account account);
}

public sealed class LiveServiceClientFactory(IServiceProvider services) : IServiceClientFactory
{
    public IFitatuClient CreateFitatuClient(Account account) => services.GetRequiredService<FitatuClient>();

    public ISuuntoClient CreateSuuntoClient(Account account) => services.GetRequiredService<SuuntoClient>();
}
