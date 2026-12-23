using System.Buffers.Text;
using System.Text;
using System.Text.Json;

namespace BodyStack.Server.Tests;

internal static class Jwt
{
    /// <summary>A token that nobody signed. The app only reads what it says.</summary>
    public static string Create(object payload)
        => $"{Encode("""{"alg":"none","typ":"JWT"}""")}.{Encode(JsonSerializer.Serialize(payload))}.";

    private static string Encode(string json) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));
}
