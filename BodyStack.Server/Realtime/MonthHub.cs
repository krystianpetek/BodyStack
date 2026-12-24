using System.Text.Json.Serialization;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Imports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BodyStack.Server.Realtime;

/// <summary>Sends live progress of recalculating a month and of importing the whole history, and tells when newer data has come.</summary>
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

    /// <summary>A fetch in the background has ended, well or not. The page asks for the data itself.</summary>
    Task Fetched(FetchEnded fetch);
}

/// <param name="Error">Stable error code when the recalculation stopped early.</param>
public sealed record MonthProgress(string Month, int Done, int Total, string? Error = null);

public sealed record DayReady(DateOnly Date);

/// <param name="Date">Null when it concerns every day.</param>
public sealed record FetchEnded(
    [property: JsonConverter(typeof(JsonStringEnumConverter<DataSource>))] DataSource Source, DateOnly? Date);
