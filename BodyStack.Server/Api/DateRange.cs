using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;

namespace BodyStack.Server.Api;

public readonly record struct DateRange(DateOnly From, DateOnly To)
{
    private const int MaxDays = 366;

    public bool Contains(DateOnly date) => date >= From && date <= To;

    /// <summary>Fills in missing ends: until today in the account's time zone, and <paramref name="defaultDays"/> back.</summary>
    public static DateRange Create(RouteDate? from, RouteDate? to, TimeProvider clock, Account account, int defaultDays = 30)
    {
        var end = to?.Value ?? DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());
        var range = new DateRange(from?.Value ?? end.AddDays(-defaultDays), end);

        return range.To.DayNumber - range.From.DayNumber <= MaxDays
            ? range
            : throw new BadHttpRequestException($"A range can cover at most {MaxDays} days.");
    }
}
