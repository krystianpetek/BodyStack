using BodyStack.Server.Domain.Accounts;
using Microsoft.AspNetCore.Identity;

namespace BodyStack.Server.Application.Accounts;

/// <summary>
/// Makes an account from the command line of the server. This is the only way to make one; the demo account makes itself.
/// </summary>
public static class CreateAccountCommand
{
    public const string Name = "create-account";

    private const string Usage = $"Usage: {Name} --email <email> [--time-zone <IANA time zone, default {Account.DefaultTimeZoneId}>]";

    /// <returns>The exit code for the process.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, Func<string?> readPassword)
    {
        if (!TryReadOptions(args, out var email, out var timeZoneId))
        {
            Console.Error.WriteLine(Usage);
            return 1;
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var timeZone) || !timeZone.HasIanaId)
        {
            Console.Error.WriteLine($"Unknown time zone '{timeZoneId}'. Use an IANA name such as {Account.DefaultTimeZoneId}.");
            return 1;
        }

        var password = readPassword();
        if (password is null)
        {
            Console.Error.WriteLine("The passwords are different.");
            return 1;
        }

        using var scope = services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var result = await accounts.CreateAsync(
            new Account { UserName = email, Email = email, TimeZoneId = timeZoneId },
            password);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                Console.Error.WriteLine(error.Description);
            }

            return 1;
        }

        Console.WriteLine($"Created the account {email}.");
        return 0;
    }

    private static bool TryReadOptions(string[] args, out string email, out string timeZoneId)
    {
        email = "";
        timeZoneId = Account.DefaultTimeZoneId;

        if (args.Length % 2 != 0)
        {
            return false;
        }

        foreach (var option in args.Chunk(2))
        {
            switch (option[0])
            {
                case "--email":
                    email = option[1];
                    break;
                case "--time-zone":
                    timeZoneId = option[1];
                    break;
                default:
                    return false;
            }
        }

        return email.Length > 0;
    }
}
