using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Days;
using BodyStack.Server.Integrations.Demo;

namespace BodyStack.Server.Api;

public readonly record struct DateRange(DateOnly From, DateOnly To)
{
    /// <summary>A leap year.</summary>
    private const int MaxDays = 366;

    public bool Contains(DateOnly date) => date >= From && date <= To;

    /// <summary>Fills in missing ends: until today in the account's time zone, and <paramref name="defaultDays"/> back.</summary>
    public static DateRange Create(RouteDate? from, RouteDate? to, TimeProvider clock, Account account, int defaultDays = 30)
    {
        var end = to?.Value ?? DayCalendar.DateOf(clock.GetUtcNow(), account.GetTimeZone());
        var range = new DateRange(from?.Value ?? end.AddDays(-defaultDays), end);

        if (range.To.DayNumber - range.From.DayNumber >= MaxDays)
        {
            throw new BadHttpRequestException($"A range can cover at most {MaxDays} days.");
        }

        if (account.IsDemo && !new DemoStory(account.GetTimeZone(), clock).Covers(range.From, range.To))
        {
            throw new BadHttpRequestException("The demo has nothing outside its months.");
        }

        return range;
    }
}
