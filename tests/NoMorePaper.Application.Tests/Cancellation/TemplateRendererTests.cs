using NoMorePaper.Application.Cancellation;
using Xunit;

namespace NoMorePaper.Application.Tests.Cancellation;

/// <summary>The placeholders of a template: all replaced, a missing mandatory one named, an optional one allowed to be empty.</summary>
public sealed class TemplateRendererTests
{
    private static Dictionary<string, string> Values(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Key, pair => pair.Value);

    [Fact]
    public void EveryPlaceholder_IsReplaced_AndNoneIsLeft()
    {
        var result = TemplateRenderer.Render("Hallo {{Name}}, {{Name}} wohnt in {{City}}.", Values(("Name", "Anna"), ("City", "Berlin")));

        Assert.Equal("Hallo Anna, Anna wohnt in Berlin.", result.Text);
        Assert.Empty(result.Missing);
        Assert.DoesNotContain("{{", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AMandatoryValue_ThatIsMissingEmptyOrBlank_IsNamedOnceInOrderOfAppearance()
    {
        var result = TemplateRenderer.Render("{{B}} {{A}} {{B}} {{C}}", Values(("A", "  "), ("C", "x")));

        Assert.Equal(["B", "A"], result.Missing);
    }

    [Fact]
    public void AnOptionalValue_MayBeEmpty_AndIsNeverMissing()
    {
        var result = TemplateRenderer.Render("Vertrag{{Clause?}} läuft.", Values());

        Assert.Equal("Vertrag läuft.", result.Text);
        Assert.Empty(result.Missing);
    }

    [Fact]
    public void ALine_WithOnlyEmptyOptionalPlaceholders_IsDropped()
    {
        var result = TemplateRenderer.Render("Oben\n{{Number?}}\nUnten", Values());

        Assert.Equal("Oben\nUnten", result.Text);
    }

    [Fact]
    public void ABlankLine_OfTheTemplate_IsKept()
    {
        var result = TemplateRenderer.Render("Oben\n\nUnten {{X?}}", Values());

        Assert.Equal("Oben\n\nUnten ", result.Text);
    }

    [Fact]
    public void AValue_ThatLooksLikeAPlaceholder_IsPutInAsItIs()
    {
        var result = TemplateRenderer.Render("{{Name}} / {{Other}}", Values(("Name", "{{Other}}"), ("Other", "x")));

        Assert.Equal("{{Other}} / x", result.Text);
    }

    [Fact]
    public void Windows_LineBreaks_BecomeOne_Kind()
    {
        var result = TemplateRenderer.Render("a\r\nb", Values());

        Assert.Equal("a\nb", result.Text);
    }

    [Fact]
    public void Keys_ListsEachOnce_InOrder()
    {
        Assert.Equal(["A", "B", "C"], TemplateRenderer.Keys("{{A}} {{B?}} {{A}} {{C}}"));
    }
}
