namespace BodyStack.Server.Application.Connections;

/// <summary>Which data the answer may still be missing, or have in an older version.</summary>
/// <param name="Checking">Being fetched right now. A message follows when it ends, see <see cref="Realtime.IMonthClient.Fetched"/>.</param>
/// <param name="Failed">Could not be fetched a moment ago.</param>
/// <param name="Expired">Shown as last fetched, because the connection has expired.</param>
public sealed record UpdatesView(
    IReadOnlyList<DataSource> Checking, IReadOnlyList<DataSource> Failed, IReadOnlyList<DataSource> Expired)
{
    public static UpdatesView From(params (DataSource Source, UpdateState State)[] updates)
        => new(In(updates, UpdateState.Checking), In(updates, UpdateState.Failed), In(updates, UpdateState.Expired));

    /// <summary>The same with one more source, which may be there already.</summary>
    public UpdatesView With(DataSource source, UpdateState state)
    {
        var other = From((source, state));
        return new([.. Checking.Union(other.Checking)], [.. Failed.Union(other.Failed)], [.. Expired.Union(other.Expired)]);
    }

    private static List<DataSource> In((DataSource Source, UpdateState State)[] updates, UpdateState state)
        => updates.Where(update => update.State == state).Select(update => update.Source).ToList();
}
