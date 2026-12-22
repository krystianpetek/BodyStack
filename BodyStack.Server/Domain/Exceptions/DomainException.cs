namespace BodyStack.Server.Domain.Exceptions;

/// <summary>An expected failure with a stable code that is safe to show to the client.</summary>
public abstract class DomainException(string errorCode, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string ErrorCode { get; } = errorCode;
}
