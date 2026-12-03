using System.Text.RegularExpressions;

namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// Fills a letter template: <c>{{Key}}</c> is mandatory, <c>{{Key?}}</c> optional. A mandatory key without a value
/// (missing, empty or blank) is named in <see cref="TemplateRendering.Missing"/> and blocks the letter. An optional one
/// without a value becomes empty, and a line that held only optional keys and ends up blank is dropped. Values are put in
/// once, never searched for further keys. Pure logic.
/// </summary>
public static partial class TemplateRenderer
{
    public static TemplateRendering Render(string template, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);

        var missing = new List<string>();
        var lines = new List<string>();
        foreach (var line in template.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            var keys = Placeholder().Matches(line);
            var rendered = Placeholder().Replace(line, match =>
            {
                var key = match.Groups[1].Value;
                if (values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }

                if (match.Groups[2].Success)
                {
                    return string.Empty;
                }

                if (!missing.Contains(key))
                {
                    missing.Add(key);
                }

                return string.Empty;
            });

            // "{{CustomerNumberLine?}}" on its own line leaves no hole in the letter.
            if (keys.Count > 0 && rendered.Length == 0 && keys.All(match => match.Groups[2].Success))
            {
                continue;
            }

            lines.Add(rendered);
        }

        return new TemplateRendering(string.Join('\n', lines), missing);
    }

    /// <summary>The mandatory and optional keys of a template, in order of first appearance.</summary>
    public static IReadOnlyList<string> Keys(string template)
    {
        ArgumentNullException.ThrowIfNull(template);
        return [.. Placeholder().Matches(template).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal)];
    }

    [GeneratedRegex(@"\{\{(\w+)(\?)?\}\}")]
    private static partial Regex Placeholder();
}
