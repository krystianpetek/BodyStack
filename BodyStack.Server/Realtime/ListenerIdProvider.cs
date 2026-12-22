using System.Security.Claims;
using BodyStack.Server.Application.Demo;
using Microsoft.AspNetCore.SignalR;

namespace BodyStack.Server.Realtime;

/// <summary>
/// Decides who gets live updates: an account, or in the demo a single visitor, because all visitors share one account.
/// </summary>
public sealed class ListenerIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => GetListenerId(connection.User);

    public static string? GetListenerId(ClaimsPrincipal user)
        => DemoVisitor.FindId(user) ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
}
