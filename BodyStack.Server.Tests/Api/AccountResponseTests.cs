using BodyStack.Server.Domain.Accounts;
using Xunit;
using static BodyStack.Server.Api.AccountEndpoints;

namespace BodyStack.Server.Tests.Api;

public sealed class AccountResponseTests
{
    [Theory]
    [InlineData("Europe/Warsaw", "2026-12-22")]
    [InlineData("America/New_York", "2026-12-21")]
    public void Today_is_the_date_in_the_accounts_own_time_zone(string timeZone, string today)
    {
        var account = new Account { Email = "ola@example.com", TimeZoneId = timeZone };

        var response = AccountResponse.From(account, DateTimeOffset.Parse("2026-12-21T23:30:00Z"));

        Assert.Equal(DateOnly.Parse(today), response.Today);
    }
}
