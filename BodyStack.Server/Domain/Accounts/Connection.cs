namespace BodyStack.Server.Domain.Accounts;

public enum ConnectionService
{
    Fitatu,
    Suunto,

    /// <summary>intervals.icu, where the weight comes from, and what stands in for the other two.</summary>
    Intervals,
}

public enum ConnectionStatus
{
    Disconnected,
    Connected,
    Expired,
}

/// <summary>The link between an account and one outside service. An account has at most one per service.</summary>
public sealed class Connection
{
    public Guid AccountId { get; init; }
    public ConnectionService Service { get; init; }

    /// <summary>The person's id in the outside service, when that service needs one.</summary>
    public string? ExternalUserId { get; set; }

    public required string ProtectedToken { get; set; }
    public string? ProtectedRefreshToken { get; set; }

    public DateTimeOffset ConnectedAt { get; set; }

    /// <summary>When data was last stored from the service. Kept only for services that are asked now and then.</summary>
    public DateTimeOffset? FetchedAt { get; set; }

    /// <summary>Set when the service rejected the tokens. The person has to connect again.</summary>
    public DateTimeOffset? ExpiredAt { get; set; }
}
