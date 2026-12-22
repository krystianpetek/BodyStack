using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Domain.Accounts;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

namespace BodyStack.Server.Api;

public static class AccountEndpoints
{
    public const string SignInRateLimit = "sign-in";

    public sealed record SignInRequest(string? Email, string? Password);

    public sealed record AccountResponse(string Email, bool IsDemo);

    public static void MapAccountEndpoints(this IEndpointRouteBuilder api)
    {
        var account = api.MapGroup("/account").AllowAnonymous();

        // Also hands out the CSRF token, so the client calls this first.
        account.MapGet("/", async (HttpContext http, IAntiforgery antiforgery, CurrentAccount current) =>
        {
            Csrf.SendToken(http, antiforgery);
            return await current.FindAsync() is { } signedIn
                ? Results.Ok(new AccountResponse(signedIn.Email!, signedIn.IsDemo))
                : Results.Unauthorized();
        });

        account.MapPost("/sign-in", SignInAsync).RequireRateLimiting(SignInRateLimit).AllowInDemo();

        account.MapPost("/sign-out", async (HttpContext http, IAntiforgery antiforgery, SignInManager<Account> signIn) =>
        {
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
        SignInManager<Account> signIn)
    {
        var password = request.Password ?? "";
        var account = await accounts.FindByEmailAsync(request.Email ?? "");
        if (account is null or { IsDemo: true })
        {
            // The demo is only opened through its own endpoint. Spend as long as a real check, so the response time does not reveal which emails have an account.
            accounts.PasswordHasher.HashPassword(new Account(), password);
            return Results.Unauthorized();
        }

        var result = await signIn.PasswordSignInAsync(account, password, isPersistent: true, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            // A locked account gets the same answer as a wrong password.
            return Results.Unauthorized();
        }

        Csrf.SendToken(http, antiforgery);
        return Results.NoContent();
    }
}
