namespace BodyStack.Server.Domain.Exceptions;

/// <summary>A GPX file that no profile can be read from.</summary>
public sealed class GpxRefusedException(string errorCode) : DomainException(errorCode, "The GPX file was refused.")
{
    public const string Unreadable = "gpx_unreadable";
    public const string WithoutHeights = "gpx_without_heights";
    public const string WrongLength = "gpx_wrong_length";
    public const string TooLarge = "gpx_too_large";
}

public sealed class TooManyRacesException() : DomainException("too_many_races", "The account has as many races as it can have.");

/// <summary>The account has no such race. Says nothing about whether another account does.</summary>
public sealed class RaceNotFoundException() : DomainException("race_not_found", "There is no such race.");
