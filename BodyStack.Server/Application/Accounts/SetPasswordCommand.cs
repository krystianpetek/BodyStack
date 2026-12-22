using BodyStack.Server.Domain.Accounts;
using Microsoft.AspNetCore.Identity;

namespace BodyStack.Server.Application.Accounts;

/// <summary>Gives an account a new password from the command line of the server, and ends all its sessions.</summary>
public static class SetPasswordCommand
{
    public const string Name = "set-password";

    private const string Usage = $"Usage: {Name} --email <email>";

    /// <returns>The exit code for the process.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, Func<string?> readPassword)
    {
        if (args is not ["--email", var email])
        {
            return Fail(Usage);
        }

        using var scope = services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        if (await accounts.FindByEmailAsync(email) is not { IsDemo: false } account)
        {
            return Fail($"There is no account {email}.");
        }

        if (readPassword() is not { } password)
        {
            return Fail("The passwords are different.");
        }

        foreach (var validator in accounts.PasswordValidators)
        {
            var validation = await validator.ValidateAsync(accounts, account, password);
            if (!validation.Succeeded)
            {
                return Fail(validation);
            }
        }

        // Saves the password together with the new stamp, which ends every session signed in with the old one.
        account.PasswordHash = accounts.PasswordHasher.HashPassword(account, password);
        var result = await accounts.UpdateSecurityStampAsync(account);
        if (!result.Succeeded)
        {
            return Fail(result);
        }

        Console.WriteLine($"Set a new password for {email}. Browsers that are signed in will be signed out within minutes.");
        return 0;
    }

    private static int Fail(IdentityResult result) => Fail([.. result.Errors.Select(error => error.Description)]);

    private static int Fail(params string[] messages)
    {
        foreach (var message in messages)
        {
            Console.Error.WriteLine(message);
        }

        return 1;
    }
}
