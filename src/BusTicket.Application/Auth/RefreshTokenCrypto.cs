using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace BusTicket.Application.Auth;

/// <summary>
/// Refresh token generation: 32 cryptographically random bytes, base64url encoded for the client.
/// Only the SHA-256 hash is stored, so the database never holds a usable token.
/// </summary>
public static class RefreshTokenCrypto
{
    public const int TokenByteLength = 32;

    /// <summary>Length of a generated token in characters (base64url of 32 bytes, no padding).</summary>
    public const int TokenLength = 43;

    public static (string Token, string Hash) Generate()
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenByteLength));
        return (token, Hash(token));
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
