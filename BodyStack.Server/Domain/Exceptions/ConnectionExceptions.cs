using BodyStack.Server.Domain.Accounts;

namespace BodyStack.Server.Domain.Exceptions;

/// <summary>The account has no usable connection to a service, so the person has to connect it (again).</summary>
public sealed class ConnectionUnavailableException(ConnectionService service, ConnectionStatus status)
    : DomainException(
        status == ConnectionStatus.Expired ? "connection_expired" : "connection_missing",
        $"The {service} connection is {status.ToString().ToLowerInvariant()}.")
{
    public ConnectionService Service { get; } = service;
}

/// <summary>The service refused the sign-in details or key given for a new connection.</summary>
public sealed class ConnectionRejectedException(ConnectionService service)
    : DomainException("connection_rejected", $"{service} did not accept these sign-in details.");

/// <summary>The service answered that a token is not valid (any more).</summary>
public sealed class ServiceUnauthorizedException(ConnectionService service)
    : DomainException("service_unauthorized", $"{service} did not accept the token.");

/// <summary>The service could not be reached or answered with something unusable.</summary>
public sealed class ServiceUnavailableException(ConnectionService service, Exception? innerException = null)
    : DomainException("service_unavailable", $"{service} is not available right now.", innerException);
