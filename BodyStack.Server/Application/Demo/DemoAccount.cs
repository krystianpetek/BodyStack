using BodyStack.Server.Application.Connections;
using BodyStack.Server.Domain.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BodyStack.Server.Application.Demo;

/// <summary>The one account that all visitors of the demo share. It has no password, so only the demo endpoint opens it.</summary>
public sealed class DemoAccount(UserManager<Account> accounts, ConnectionStore connections)
{
    // Nobody can own an address under .invalid.
    public const string Email = "demo@bodystack.invalid";

    public Task<Account> GetAsync(CancellationToken cancellationToken)
        => accounts.Users.SingleAsync(account => account.IsDemo, cancellationToken);

    /// <summary>Makes sure the demo account exists and is connected. Safe to run at every start.</summary>
    public async Task EnsureCreatedAsync(CancellationToken cancellationToken)
    {
        var account = await accounts.Users.SingleOrDefaultAsync(a => a.IsDemo, cancellationToken);
        if (account is null)
        {
            account = new Account { UserName = Email, Email = Email, IsDemo = true };
            var result = await accounts.CreateAsync(account);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"The demo account could not be created: {string.Join(" ", result.Errors.Select(e => e.Description))}");
            }
        }

        // The tokens are placeholders. They become unreadable when the server gets new keys, so check them every time.
        foreach (var service in Enum.GetValues<ConnectionService>())
        {
            if (await connections.GetStatusAsync(account.Id, service, cancellationToken) != ConnectionStatus.Connected)
            {
                await connections.SaveAsync(
                    account.Id, service, externalUserId: "demo", token: "demo", refreshToken: null, cancellationToken);
            }
        }
    }
}
