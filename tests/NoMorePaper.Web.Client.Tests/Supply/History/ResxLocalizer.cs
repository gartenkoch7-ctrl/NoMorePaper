using System.Globalization;
using System.Resources;
using Microsoft.Extensions.Localization;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Tests.Supply.History;

/// <summary>The app's real texts in one language, without a host; a missing key throws, so a typo fails the test.</summary>
internal sealed class ResxLocalizer(string culture) : IStringLocalizer
{
    private static readonly ResourceManager s_strings = new("NoMorePaper.Web.Client.Localization.Strings", typeof(Strings).Assembly);

    private readonly CultureInfo _culture = CultureInfo.GetCultureInfo(culture);

    public LocalizedString this[string name] =>
        new(name, s_strings.GetString(name, _culture) ?? throw new KeyNotFoundException(name));

    public LocalizedString this[string name, params object[] arguments] =>
        new(name, string.Format(_culture, this[name].Value, arguments));

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => throw new NotSupportedException();
}
