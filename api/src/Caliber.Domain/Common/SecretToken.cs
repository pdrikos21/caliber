using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Caliber.Domain.Common;

/// <summary>
/// Secrets that Caliber hands out: refresh tokens and invitation links. The database keeps only
/// a hash, so a stolen copy of it opens nothing.
/// </summary>
internal static class SecretToken
{
    // 256 random bits cannot be guessed. That is also why a plain, fast hash is enough here,
    // while passwords, which people choose, need a slow one.
    private const int SizeInBytes = 32;

    /// <summary>Creates a new secret. The text is safe inside a link and inside a cookie.</summary>
    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SizeInBytes));

    /// <summary>What the database keeps instead of the secret: 32 bytes.</summary>
    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>Compares in constant time, so the duration of the answer says nothing about the secret.</summary>
    public static bool Matches(string token, byte[] hash) => CryptographicOperations.FixedTimeEquals(Hash(token), hash);
}
