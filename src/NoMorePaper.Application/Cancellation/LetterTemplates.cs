using System.Reflection;

namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// The fixed letter templates, text files embedded in the assembly (<c>Templates/*.txt</c>). The letters are German
/// whatever the interface language is: they go to a German provider.
/// </summary>
public static class LetterTemplates
{
    /// <returns>The template text with its <c>{{placeholders}}</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
    public static string Of(CancellationKind kind)
    {
        var file = kind switch
        {
            CancellationKind.Ordinary => "ordentlich.txt",
            CancellationKind.PriceIncrease => "sonderkuendigung.txt",
            CancellationKind.Relocation => "umzug.txt",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of cancellation."),
        };

        using var stream = typeof(LetterTemplates).Assembly.GetManifestResourceStream("Cancellation.Templates." + file)
            ?? throw new InvalidOperationException($"The template {file} is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
