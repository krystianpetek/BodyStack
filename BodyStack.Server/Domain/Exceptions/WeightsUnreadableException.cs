namespace BodyStack.Server.Domain.Exceptions;

/// <summary>A file with weights had no line with both a date and a weight.</summary>
public sealed class WeightsUnreadableException()
    : DomainException("weights_unreadable", "No line has both a date and a weight.");

/// <summary>A file with weights says that they are in pounds, stones or another unit. Read as kilograms, they would be believable but wrong.</summary>
public sealed class WeightsInOtherUnitException()
    : DomainException("weights_other_unit", "The weights in the file are not in kilograms.");
