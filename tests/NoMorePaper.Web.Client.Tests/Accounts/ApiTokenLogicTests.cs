using NoMorePaper.Web.Client.Accounts;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Accounts;

public sealed class ApiTokenLogicTests
{
    private static readonly Guid s_a = Guid.NewGuid();
    private static readonly Guid s_b = Guid.NewGuid();
    private static readonly Guid s_c = Guid.NewGuid();

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("Flur-Display", true)]
    [InlineData("  Flur  ", true)]
    public void Name_NeedsSomethingBesidesBlanks(string? name, bool valid) => Assert.Equal(valid, ApiTokenName.IsValid(name));

    [Fact]
    public void Name_AllowsSixtyCharacters_NotSixtyOne()
    {
        Assert.True(ApiTokenName.IsValid(new string('a', 60)));
        Assert.False(ApiTokenName.IsValid(new string('a', 61)));
        Assert.True(ApiTokenName.IsValid(" " + new string('a', 60) + " "));
    }

    [Fact]
    public void Clean_TrimsTheBlanksAroundTheName() => Assert.Equal("Küche", ApiTokenName.Clean("  Küche "));

    [Fact]
    public void AfterRevoke_TakesTheKeyAtTheSamePlace()
        => Assert.Equal(ApiTokenFocus.Revoke(s_c), ApiTokenFocus.AfterRevoke([s_a, s_b, s_c], [s_a, s_c], s_b));

    [Fact]
    public void AfterRevoke_OfTheLastKey_TakesThePreviousOne()
        => Assert.Equal(ApiTokenFocus.Revoke(s_b), ApiTokenFocus.AfterRevoke([s_a, s_b, s_c], [s_a, s_b], s_c));

    [Fact]
    public void AfterRevoke_WithNoKeyLeft_GoesToTheNameField()
        => Assert.Equal(ApiTokenFocus.NameField, ApiTokenFocus.AfterRevoke([s_a], [], s_a));

    [Fact]
    public void AfterRevoke_OfAnUnknownKey_StaysInTheList()
        => Assert.Equal(ApiTokenFocus.Revoke(s_a), ApiTokenFocus.AfterRevoke([s_a, s_b], [s_a, s_b], Guid.NewGuid()));

    [Fact]
    public void Revoke_IdIsStableAndWithoutDashes()
        => Assert.Equal("tok-revoke-" + s_a.ToString("N"), ApiTokenFocus.Revoke(s_a));
}
