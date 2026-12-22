namespace BodyStack.Server.Domain.Exceptions;

/// <summary>Something was asked for too often, or too much of it is running already.</summary>
public sealed class LimitReachedException(string errorCode, TimeSpan retryAfter)
    : DomainException(errorCode, "A limit was reached.")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}
