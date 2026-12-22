using System.Text;

namespace BodyStack.Server.Application.Accounts;

/// <summary>
/// Reads a password that is typed in or piped through standard input, so it never ends up in the shell history or
/// process list.
/// </summary>
public static class ConsolePassword
{
    /// <returns>Null when the password was repeated differently.</returns>
    public static string? Read()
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
