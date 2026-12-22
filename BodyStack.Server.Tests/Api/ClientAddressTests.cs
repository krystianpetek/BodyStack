using System.Net;
using BodyStack.Server.Api;
using Xunit;

namespace BodyStack.Server.Tests.Api;

public sealed class ClientAddressTests
{
    [Theory]
    [InlineData("203.0.113.9", "203.0.113.9")]
    [InlineData("::ffff:203.0.113.9", "203.0.113.9")]
    [InlineData("2001:db8:1:2:aaaa::1", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2:bbbb::2", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:3::1", "2001:db8:1:3::/64")]
    public void An_ipv6_network_counts_as_one_address(string address, string expected)
        => Assert.Equal(expected, ClientAddress.Normalize(IPAddress.Parse(address)));
}
