using System.Text;
using BodyStack.Server.Domain.Accounts;
using Microsoft.AspNetCore.Identity;

namespace BodyStack.Server.Application.Accounts;

/// <summary>
/// Makes an account from the command line of the server. This is the only way to make one; the demo account makes itself.
/// The password is typed in or piped through standard input, so it never ends up in the shell history or process list.
/// </summary>
public static class CreateAccountCommand
{
    public const string Name = "create-account";

    private const string Usage = $"Usage: {Name} --email <email> [--time-zone <IANA time zone, default {Account.DefaultTimeZoneId}>]";

    /// <returns>The exit code for the process.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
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

        var password = ReadPassword();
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

    private static string? ReadPassword()
    {
        if (Console.IsInputRedirected)
        {
            return Console.In.ReadLine() ?? "";
        }

        var password = Prompt("Password: ");
        return Prompt("Repeat the password: ") == password ? password : null;
    }

    private static string Prompt(string label)
    {
        Console.Write(label);
        var typed = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return typed.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                typed.Length = Math.Max(0, typed.Length - 1);
            }
            else if (key.KeyChar != '\0')
            {
                typed.Append(key.KeyChar);
            }
        }
    }
}
