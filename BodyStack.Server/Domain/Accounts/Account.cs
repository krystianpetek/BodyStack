using Microsoft.AspNetCore.Identity;

namespace BodyStack.Server.Domain.Accounts;

public sealed class Account : IdentityUser<Guid>
{
    public const string DefaultTimeZoneId = "Europe/Warsaw";

    /// <summary>IANA time zone that decides where this person's days begin and end.</summary>
    public string TimeZoneId { get; set; } = DefaultTimeZoneId;

    /// <summary>The public demo account, whose connections return made-up data (ADR 0002).</summary>
    public bool IsDemo { get; set; }

    public TimeZoneInfo GetTimeZone() => TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
}
