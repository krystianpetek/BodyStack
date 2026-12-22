using System.Security.Cryptography;
using BodyStack.Server.Domain.Accounts;
using Microsoft.AspNetCore.DataProtection;

namespace BodyStack.Server.Infrastructure.Security;

/// <summary>Encrypts connection tokens. A token encrypted for one account and service cannot be read for another.</summary>
public sealed class ConnectionTokenProtector(IDataProtectionProvider provider)
{
    public string Protect(Guid accountId, ConnectionService service, string token)
        => CreateProtector(accountId, service).Protect(token);

    /// <returns>Null when the token cannot be read, for example because the keys were lost.</returns>
    public string? Unprotect(Guid accountId, ConnectionService service, string protectedToken)
    {
        try
        {
            return CreateProtector(accountId, service).Unprotect(protectedToken);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private IDataProtector CreateProtector(Guid accountId, ConnectionService service)
        => provider.CreateProtector("BodyStack.ConnectionTokens.v1", accountId.ToString(), service.ToString());
}
