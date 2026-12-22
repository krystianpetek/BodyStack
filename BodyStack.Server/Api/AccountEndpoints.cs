using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

namespace BodyStack.Server.Api;

public static class AccountEndpoints
{
    // The longest email an account can have. Longer ones would only fill the memory of the limits.
    private const int MaxEmailLength = 256;

    public sealed record SignInRequest(string? Email, string? Password);

    /// <param name="Today">The date in the account's own time zone, which may differ from the browser's.</param>
    public sealed record AccountResponse(string Email, bool IsDemo, DateOnly Today)
    {
        public static AccountResponse From(Account account, DateTimeOffset now)
            => new(account.Email!, account.IsDemo, DayCalendar.DateOf(now, account.GetTimeZone()));
    }

    public static void MapAccountEndpoints(this IEndpointRouteBuilder api)
    {
        var account = api.MapGroup("/account").AllowAnonymous();

        // Also hands out the CSRF token, so the client calls this first.
        account.MapGet("/", async (
            HttpContext http, IAntiforgery antiforgery, CurrentAccount current, TimeProvider clock) =>
        {
            Csrf.SendToken(http, antiforgery);
            return await current.FindAsync() is { } signedIn
                ? Results.Ok(AccountResponse.From(signedIn, clock.GetUtcNow()))
                : Results.Unauthorized();
        });

        account.MapPost("/sign-in", SignInAsync).RequireRateLimiting(RequestLimits.SignIn).AllowInDemo();

        account.MapPost("/sign-out", async (
            HttpContext http,
            IAntiforgery antiforgery,
            CurrentAccount current,
            UserManager<Account> accounts,
            SignInManager<Account> signIn) =>
        {
            // Ends the account's sessions in other browsers too. Visitors of the demo share an account, so not there.
            if (await current.FindAsync() is { IsDemo: false } account)
            {
                await accounts.UpdateSecurityStampAsync(account);
            }

            await signIn.SignOutAsync();
            http.User = new();
            Csrf.SendToken(http, antiforgery);
            return Results.NoContent();
        }).AllowInDemo();
    }

    private static async Task<IResult> SignInAsync(
        SignInRequest request,
        HttpContext http,
        IAntiforgery antiforgery,
        UserManager<Account> accounts,
        SignInManager<Account> signIn,
        SignInLimits limits)
    {
        var password = request.Password ?? "";
        var email = accounts.NormalizeEmail(request.Email ?? "")!;
        if (email.Length > MaxEmailLength)
        {
            throw new BadHttpRequestException("The email is too long.");
        }

        limits.CountAttempt(email, ClientAddress.Of(http));

        var account = await accounts.FindByEmailAsync(email);
        if (account is null or { IsDemo: true })
        {
            // The demo is only opened through its own endpoint. Spend as long as a real check, so the response time does not reveal which emails have an account.
            accounts.PasswordHasher.HashPassword(new Account(), password);
            return Results.Unauthorized();
        }

        if (!await accounts.CheckPasswordAsync(account, password))
        {
            return Results.Unauthorized();
        }

        await signIn.SignInAsync(account, isPersistent: true);
        Csrf.SendToken(http, antiforgery);
        return Results.NoContent();
    }
}
