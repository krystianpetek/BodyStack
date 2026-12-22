using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Domain.Exceptions;
using Xunit;

namespace BodyStack.Server.Tests.Application;

public sealed class SignInLimitsTests
{
    private readonly SignInLimits _limits = new();

    [Fact]
    public void An_address_can_only_try_so_often_for_one_email()
    {
        for (var i = 0; i < SignInLimits.MaxPerAddress; i++)
        {
            _limits.CountAttempt("anna", "home");
        }

        var refusal = Assert.Throws<LimitReachedException>(() => _limits.CountAttempt("anna", "home"));
        Assert.InRange(refusal.RetryAfter, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(15));
        _limits.CountAttempt("anna", "elsewhere");
        _limits.CountAttempt("ben", "home");
    }
}
