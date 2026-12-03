using System.Security.Cryptography;

namespace NoMorePaper.Application.Integration;

/// <summary>Tokens from <see cref="RandomNumberGenerator"/>, the operating system's cryptographic source.</summary>
public sealed class RandomApiTokenGenerator : IApiTokenGenerator
{
    public string NewToken() =>
        ApiTokenSecret.Prefix + RandomNumberGenerator.GetString(ApiTokenSecret.Alphabet, ApiTokenSecret.RandomLength);
}
