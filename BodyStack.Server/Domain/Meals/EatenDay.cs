namespace BodyStack.Server.Domain.Meals;

public enum EatenDayStatus
{
    Pending,
    Ready,
    Error,
}

/// <summary>Everything entered in Fitatu for one of an account's days, as last fetched.</summary>
public sealed class EatenDay
{
    public Guid AccountId { get; init; }
    public DateOnly Date { get; init; }

    /// <summary>Outcome of the latest attempt to fetch the day.</summary>
    public EatenDayStatus Status { get; set; }

    /// <summary>Null until the day was fetched once. An empty list means nothing was entered.</summary>
    public IReadOnlyList<Meal>? Meals { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
