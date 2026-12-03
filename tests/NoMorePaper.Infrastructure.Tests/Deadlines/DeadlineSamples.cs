using System.Globalization;
using System.Text.Json;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Recognition;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>
/// The 20 self-made documents of <c>Deadlines/Samples</c> with their known deadlines (<c>expected.json</c>): each
/// expected deadline as the right answer of the model and the day it is due. The same set for the checks alone and
/// for the measurement with a real Ollama.
/// </summary>
internal static class DeadlineSamples
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "Deadlines", "Samples");

    public static IReadOnlyList<DeadlineSample> Load()
    {
        using var expected = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "expected.json")));
        return [.. expected.RootElement.GetProperty("documents").EnumerateObject().Select(sample => new DeadlineSample(
            sample.Name,
            File.ReadAllText(Path.Combine(Folder, sample.Name)),
            sample.Value.GetProperty("correspondent").GetString(),
            Day(sample.Value.GetProperty("documentDate")),
            sample.Value.GetProperty("hints").GetBoolean(),
            [.. sample.Value.GetProperty("deadlines").EnumerateArray().Select(Expected)]))];
    }

    /// <summary>What the checks keep of an answer, as the sample lists it: kind and day.</summary>
    public static IReadOnlyList<(DeadlineKind Kind, DateOnly Due)> Found(DeadlineSample sample, DeadlineAssessment assessment) =>
        [.. DeadlineChecks.Apply(assessment.Candidates, sample.Text, Guid.CreateVersion7(), sample.DocumentDate, sample.DocumentDate, DateTimeOffset.UnixEpoch)
            .Deadlines.Select(deadline => (deadline.Kind, deadline.DueDate))];

    private static (DeadlineKind Kind, DateOnly Due, string Answer) Expected(JsonElement deadline)
    {
        var answer = deadline.GetProperty("answer").GetRawText();
        var kind = DeadlineAnswer.Parse($$"""{"deadlines":[{{answer}}]}""").Candidates[0].Kind
            ?? throw new InvalidDataException("Every expected deadline has a kind.");
        return (kind, Day(deadline.GetProperty("due")), answer);
    }

    private static DateOnly Day(JsonElement value) =>
        DateOnly.ParseExact(value.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
