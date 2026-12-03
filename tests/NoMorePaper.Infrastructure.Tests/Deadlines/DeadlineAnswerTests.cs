using System.Text.Json.Nodes;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Recognition;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>Reading the model's deadline answer, and the grammar it is held to.</summary>
public sealed class DeadlineAnswerTests
{
    [Fact]
    public void Parse_ReadsEveryField()
    {
        var answer = DeadlineAnswer.Parse(
            """
            {"deadlines":[
              {"kind":"Termin","date":"2026-12-03","relative":null,"time":"09:30","what":" Zahnarzt ","amount":null,"currency":null},
              {"kind":"widerspruch","date":null,"relative":{"amount":1,"unit":"Monate"},"time":null,"what":"Widerspruch einlegen","amount":null,"currency":null},
              {"kind":"Kündigung","date":"0000-12-31","relative":null,"time":null,"what":"","amount":null,"currency":null},
              {"kind":"Zahlung","date":"2026-12-15","relative":null,"time":null,"what":null,"amount":84.20004,"currency":"usd"}
            ]}
            """);

        Assert.Equal(4, answer.Candidates.Count);
        var appointment = answer.Candidates[0];
        Assert.Equal((DeadlineKind.Appointment, new DateOnly(2026, 12, 3), new TimeOnly(9, 30), "Zahnarzt"), (appointment.Kind, appointment.Date, appointment.Time, appointment.What));
        var objection = answer.Candidates[1];
        Assert.Equal((DeadlineKind.Objection, (DateOnly?)null, new RelativeSpan(1, RelativeUnit.Months)), (objection.Kind, objection.Date, objection.Relative));
        var cancellation = answer.Candidates[2];
        Assert.Equal((DeadlineKind.Cancellation, (DateOnly?)null, 31, 12, (string?)null), (cancellation.Kind, cancellation.Date, cancellation.Day, cancellation.Month, cancellation.What));
        var payment = answer.Candidates[3];
        Assert.Equal((84.2m, "EUR"), (payment.Amount?.Value, payment.Amount?.Currency));
    }

    [Theory]
    [InlineData("""{"kind":"Mahnung","date":"2026-02-30","time":"25:00","amount":-3,"relative":{"amount":0,"unit":"Tage"}}""")]
    [InlineData("""{"kind":3,"date":"15.12.2026","time":"9 Uhr","amount":"84,20","relative":{"amount":2,"unit":"Jahre"}}""")]
    [InlineData("""{"date":"0000-13-01","relative":"14 Tage"}""")]
    public void Parse_EmptiesValuesOfTheWrongFormOrRange(string item)
    {
        var candidate = Assert.Single(DeadlineAnswer.Parse($$"""{"deadlines":[{{item}}]}""").Candidates);

        Assert.Equal(new DeadlineCandidateValues(null, null, null, null, null, null, null), Values(candidate));
    }

    [Fact]
    public void Parse_KeepsAtMostFiveObjects()
    {
        var items = string.Join(',', Enumerable.Repeat("""{"kind":"Sonstige"}""", 7));

        Assert.Equal(5, DeadlineAnswer.Parse($$"""{"deadlines":[4,{{items}}]}""").Candidates.Count);
    }

    [Theory]
    [InlineData("""{"deadline":[]}""")]
    [InlineData("""{"deadlines":{}}""")]
    [InlineData("""[]""")]
    [InlineData("""{"deadlines":[""")]
    public void Parse_RefusesAnAnswerWithoutAList(string content) =>
        Assert.Throws<InvalidDataException>(() => DeadlineAnswer.Parse(content));

    [Fact]
    public void Schema_OffersTheFixedKindsAndUnits_AndAllowsNoYear()
    {
        var schema = DeadlineSchema.Create();
        var items = schema["properties"]!["deadlines"]!["items"]!;

        Assert.Equal(
            Enum.GetValues<DeadlineKind>().Select(DeadlineTitle.KindName),
            items["properties"]!["kind"]!["enum"]!.AsArray().Select(node => (string?)node));
        Assert.Equal(["Tage", "Wochen", "Monate"], DeadlineSchema.UnitNames);
        Assert.Equal(5, (int?)schema["properties"]!["deadlines"]!["maxItems"]);
        Assert.Equal(Deadline.MaxWhatLength, (int?)items["properties"]!["what"]!["maxLength"]);
        Assert.Contains("0000-12-15", DeadlinePrompt.System, StringComparison.Ordinal);
        Assert.IsType<JsonObject>(items["properties"]!["relative"]);
    }

    private static DeadlineCandidateValues Values(Application.Deadlines.DeadlineCandidate candidate) =>
        new(candidate.Kind, candidate.Date, candidate.Day, candidate.Relative, candidate.Time, candidate.What, candidate.Amount?.Value);

    private sealed record DeadlineCandidateValues(
        DeadlineKind? Kind, DateOnly? Date, int? Day, RelativeSpan? Relative, TimeOnly? Time, string? What, decimal? Amount);
}
