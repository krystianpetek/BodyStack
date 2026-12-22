using BodyStack.Server.Domain.Days;

namespace BodyStack.Server.Domain.Exceptions;

public sealed class MonthExportIncompleteException(YearMonth month, IReadOnlyList<DateOnly> missingDays)
    : DomainException("month_incomplete", $"{month} has days without meals data. Recalculate the month first.")
{
    public IReadOnlyList<DateOnly> MissingDays { get; } = missingDays;
}
