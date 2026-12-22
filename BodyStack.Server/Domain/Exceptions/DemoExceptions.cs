namespace BodyStack.Server.Domain.Exceptions;

/// <summary>A visitor tried to change something in the demo, which all visitors share.</summary>
public sealed class DemoReadOnlyException()
    : DomainException("demo_read_only", "This cannot be changed in the demo.");

/// <summary>A visitor of the demo cannot start another recalculation right now.</summary>
public sealed class DemoLimitException(string errorCode, TimeSpan retryAfter)
    : DomainException(errorCode, "The demo cannot recalculate another month right now.")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}
