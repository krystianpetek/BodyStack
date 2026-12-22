namespace BodyStack.Server.Domain.Imports;

public enum HistoryImportStatus
{
    Running,

    /// <summary>The person stopped it. It can go on from the same day.</summary>
    Stopped,

    /// <summary>It gave up because of <see cref="HistoryImport.ErrorCode"/>. It can go on from the same day.</summary>
    Failed,

    Finished,
}

/// <summary>
/// Fetching everything an account ever recorded, from today back to the first day. An account has at most one. The day
/// it has reached is stored, so it goes on after a restart.
/// </summary>
public sealed class HistoryImport
{
    /// <summary>Meals are looked for until this many days in a row had none, because Fitatu cannot tell which day was the first.</summary>
    public const int EmptyDaysBeforeEnd = 365;

    public Guid AccountId { get; init; }

    public HistoryImportStatus Status { get; set; }

    /// <summary>The day the import started from, which is the newest one.</summary>
    public DateOnly NewestDate { get; init; }

    /// <summary>The day to fetch next. Each one after it is a day older.</summary>
    public DateOnly NextDate { get; set; }

    /// <summary>How many days in a row had no meals, up to the last one done.</summary>
    public int EmptyDays { get; set; }

    /// <summary>Suunto exports everything at once, so it is asked only once.</summary>
    public bool WatchDone { get; set; }

    /// <summary>The first day with watch data. Null until it was read, or when there is none.</summary>
    public DateOnly? FirstWatchDate { get; set; }

    /// <summary>The first day with meals found so far.</summary>
    public DateOnly? FirstMealDate { get; set; }

    public string? ErrorCode { get; set; }

    public DateTimeOffset StartedAt { get; init; }

    /// <summary>When its latest day was done. The import that waited longest goes next.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Counts a day as done and moves on to the one before it.</summary>
    public void Advance(bool hasMeals)
    {
        if (hasMeals)
        {
            FirstMealDate = NextDate;
        }

        EmptyDays = hasMeals ? 0 : EmptyDays + 1;
        NextDate = NextDate.AddDays(-1);

        var watchCovered = FirstWatchDate is not { } first || NextDate < first;
        if ((watchCovered && EmptyDays >= EmptyDaysBeforeEnd) || NextDate.Year < 2000)
        {
            Status = HistoryImportStatus.Finished;
        }
    }
}
