namespace BodyStack.Server.Domain.Exceptions;

/// <summary>A file with weights had no line with both a date and a weight.</summary>
public sealed class WeightsUnreadableException()
    : DomainException("weights_unreadable", "No line has both a date and a weight.");
