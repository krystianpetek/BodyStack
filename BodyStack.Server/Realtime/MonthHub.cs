using BodyStack.Server.Application.Imports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BodyStack.Server.Realtime;

/// <summary>Sends live progress of recalculating a month, and of importing the whole history.</summary>
/// <remarks>
/// Clients can only listen. The server addresses messages to an account or to one visitor of the demo, which
/// <see cref="ListenerIdProvider"/> takes from the sign-in cookie.
/// </remarks>
[Authorize]
public sealed class MonthHub : Hub<IMonthClient>
{
    public const string Path = "/hubs/months";
}

public interface IMonthClient
{
    Task Progress(MonthProgress progress);

    Task DayReady(DayReady day);

    /// <summary>Progress of importing the whole history of a real account.</summary>
    Task HistoryProgress(HistoryImportView progress);
}

/// <param name="Error">Stable error code when the recalculation stopped early.</param>
public sealed record MonthProgress(string Month, int Done, int Total, string? Error = null);

public sealed record DayReady(DateOnly Date);
