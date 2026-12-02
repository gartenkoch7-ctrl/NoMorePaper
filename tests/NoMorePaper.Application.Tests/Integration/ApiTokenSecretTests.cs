using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Integration;
using Xunit;

namespace NoMorePaper.Application.Tests.Integration;

/// <summary>The form, generation and hash of API tokens, and the limits of their names.</summary>
public sealed class ApiTokenSecretTests
{
    [Fact]
    public void NewTokens_AreWellFormed_AndDifferent()
    {
        var generator = new RandomApiTokenGenerator();
        var tokens = Enumerable.Range(0, 50).Select(_ => generator.NewToken()).ToList();

        Assert.All(tokens, token => Assert.True(ApiTokenSecret.IsWellFormed(token), token));
        Assert.All(tokens, token => Assert.StartsWith("nmp_", token, StringComparison.Ordinal));
        Assert.Equal(56, tokens[0].Length);
        Assert.Equal(tokens.Count, tokens.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nmp_")]
    [InlineData("nmp_ABCDEFGHIJKLMNOPQRSTUVWXYZ234567ABCDEFGHIJKLMNOPQRS")]
    [InlineData("nmp_ABCDEFGHIJKLMNOPQRSTUVWXYZ234567ABCDEFGHIJKLMNOPQRSTU")]
    [InlineData("nmp_abcdefghijklmnopqrstuvwxyz234567abcdefghijklmnopqrst")]
    [InlineData("nmp_ABCDEFGHIJKLMNOPQRSTUVWXYZ234567ABCDEFGHIJKLMNOPQRS0")]
    [InlineData("xyz_ABCDEFGHIJKLMNOPQRSTUVWXYZ234567ABCDEFGHIJKLMNOPQRST")]
    [InlineData("nmp ABCDEFGHIJKLMNOPQRSTUVWXYZ234567ABCDEFGHIJKLMNOPQRST")]
    public void Malformed_IsRefused(string? token) => Assert.False(ApiTokenSecret.IsWellFormed(token));

    [Fact]
    public void Hash_IsTheSha256OfTheToken()
    {
        const string token = "nmp_ABCDEFGHIJKLMNOPQRSTUVWXYZ234567ABCDEFGHIJKLMNOPQRST";

        var hash = ApiTokenSecret.Hash(token);

        Assert.True(ApiTokenSecret.IsWellFormed(token));
        Assert.Equal(ApiTokenSecret.HashLength, hash.Length);
        Assert.Equal(Convert.FromHexString(SecretHash.Of(token)), hash);
        Assert.NotEqual(hash, ApiTokenSecret.Hash(token.Replace('T', 'U')));
    }

    [Theory]
    [InlineData("Home Assistant", "Home Assistant")]
    [InlineData("  Küche  ", "Küche")]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("Zeile\nzwei", null)]
    public void CleanName_TrimsAndRefuses(string? name, string? expected) => Assert.Equal(expected, ApiTokenRules.CleanName(name));

    [Fact]
    public void CleanName_AllowsSixtyCharacters()
    {
        Assert.Equal(new string('a', 60), ApiTokenRules.CleanName(new string('a', 60)));
        Assert.Null(ApiTokenRules.CleanName(new string('a', 61)));
    }

    [Fact]
    public void LastUse_IsTheStartOfTheHour_InUtc()
    {
        var at = new DateTimeOffset(2026, 12, 2, 10, 59, 59, TimeSpan.FromHours(1));

        Assert.Equal(new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.Zero), ApiTokenRules.LastUseOf(at));
    }
}
