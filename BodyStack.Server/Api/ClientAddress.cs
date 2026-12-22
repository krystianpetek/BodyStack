using System.Net;
using System.Net.Sockets;

namespace BodyStack.Server.Api;

/// <summary>Where a request comes from, for limits that count by address.</summary>
public static class ClientAddress
{
    private const int NetworkBytes = 8;

    public static string Of(HttpContext http) => Normalize(http.Connection.RemoteIpAddress);

    /// <summary>
    /// An IPv6 connection usually gets a whole /64 network and can use any address in it, so the network counts as one.
    /// </summary>
    public static string Normalize(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, NetworkBytes, bytes.Length - NetworkBytes);
        return $"{new IPAddress(bytes)}/64";
    }
}
