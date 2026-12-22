using BodyStack.Server.Domain.Accounts;
using Microsoft.AspNetCore.Identity;

namespace BodyStack.Server.Application.Accounts;

/// <summary>The signed-in account, taken only from the sign-in cookie.</summary>
public sealed class CurrentAccount(IHttpContextAccessor http, UserManager<Account> accounts)
{
    /// <returns>Null when nobody is signed in or the account no longer exists.</returns>
    public Task<Account?> FindAsync() => accounts.GetUserAsync(http.HttpContext!.User);

    public async Task<Account> GetAsync()
        => await FindAsync() ?? throw new BadHttpRequestException("Not signed in.", StatusCodes.Status401Unauthorized);
}
