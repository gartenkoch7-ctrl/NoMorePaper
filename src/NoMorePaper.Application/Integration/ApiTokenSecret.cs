using System.Buffers;
using System.Security.Cryptography;
using System.Text;

namespace NoMorePaper.Application.Integration;

/// <summary>
/// The form of an API token for the integration API (ADR-0028): <see cref="Prefix"/> followed by
/// <see cref="RandomLength"/> Base32 characters (260 random bits). Only its SHA-256 is stored; 256 random bits
/// make a fast hash enough, and a stolen database opens nothing. Pure logic.
/// </summary>
public static class ApiTokenSecret
{
    /// <summary>Marks the token, so it is recognized in a configuration or by a secret scanner.</summary>
    public const string Prefix = "nmp_";

    /// <summary>RFC 4648 Base32, upper case: no 0/1/8/9, nothing to confuse when it is read out.</summary>
    public const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    /// <summary>Random characters after the prefix: 52 × 5 = 260 bits, at least the 32 bytes of the plan.</summary>
    public const int RandomLength = 52;

    /// <summary>Length of a whole token.</summary>
    public const int Length = 56;

    /// <summary>Bytes of <see cref="Hash"/>.</summary>
    public const int HashLength = 32;

    private static readonly SearchValues<char> s_alphabet = SearchValues.Create(Alphabet);

    /// <summary>Whether <paramref name="token"/> has the form of a token; anything else is refused before the store is asked.</summary>
    public static bool IsWellFormed(string? token) =>
        token is { Length: Length }
        && token.StartsWith(Prefix, StringComparison.Ordinal)
        && token.AsSpan(Prefix.Length).IndexOfAnyExcept(s_alphabet) < 0;

    /// <summary>The SHA-256 of the token as the caller sends it: what the store keeps and looks up.</summary>
    public static byte[] Hash(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return SHA256.HashData(Encoding.ASCII.GetBytes(token));
    }
}
