using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using Xunit;

namespace NoMorePaper.Application.Tests.Deadlines;

public sealed class DeadlineChecksTests
{
    private const string Text = """
        Stadtwerke München · Rechnung vom 01.11.2026
        Rechnungsbetrag 84,20 EUR, zahlbar bis zum 15.12.2026.
        Ihr Termin zur Zählerablesung: 08.12.2026 um 10:30 Uhr.
        Gegen diese Rechnung können Sie binnen eines Monats Einspruch erheben.
        """;

    private static readonly Guid s_document = Guid.CreateVersion7();
    private static readonly DateOnly s_documentDate = new(2026, 11, 1);
    private static readonly DateOnly s_today = new(2026, 11, 20);
    private static readonly DateTimeOffset s_at = new(2026, 11, 20, 8, 0, 0, TimeSpan.Zero);

    private static readonly DeadlineCandidate s_payment = new(
        DeadlineKind.Payment, new DateOnly(2026, 12, 15), null, null, null, null, "Rechnung bezahlen", new Money(84.2m, "EUR"));

    [Fact]
    public void Apply_KeepsWhatTheTextBacksUp_AsRecognizedDeadlines()
    {
        var (deadlines, rejected) = Apply(s_payment);

        var deadline = Assert.Single(deadlines);
        Assert.Equal((s_document, DeadlineKind.Payment, new DateOnly(2026, 12, 15)), (deadline.DocumentId, deadline.Kind, deadline.DueDate));
        Assert.Equal(("Rechnung bezahlen", 84.2m), (deadline.What, deadline.Amount?.Value));
        Assert.True(deadline.IsAutomatic);
        Assert.Equal((DeadlineState.Open, DeadlineSource.Recognized, s_at), (deadline.State, deadline.Source, deadline.ChangedAt));
        Assert.Empty(rejected);
    }

    [Fact]
    public void Apply_DropsADeadline_WithoutKind_OrWithADayTheTextDoesNotName()
    {
        var (deadlines, rejected) = Apply(
            s_payment with { Kind = null },
            s_payment with { Date = new DateOnly(2026, 12, 16) },
            s_payment with { Date = null },
            s_payment with { Date = null, Day = 31, Month = 12 });

        Assert.Empty(deadlines);
        Assert.Equal([DeadlineChecks.Kind, DeadlineChecks.Date, DeadlineChecks.Date, DeadlineChecks.Date], rejected);
    }

    [Fact]
    public void Apply_AddsTheYear_WhenTheTextNamesNone()
    {
        const string text = "Schreiben vom 20.11.2026. Bitte zahlen Sie bis zum 15. Januar.";

        var (fromDayMonth, _) = DeadlineChecks.Apply(
            [s_payment with { Date = null, Day = 15, Month = 1, Amount = null }], text, s_document, new DateOnly(2026, 11, 20), s_today, s_at);
        var (guessedYear, rejected) = DeadlineChecks.Apply(
            [s_payment with { Date = new DateOnly(2025, 1, 15), Amount = null }], text, s_document, new DateOnly(2026, 11, 20), s_today, s_at);

        Assert.Equal(new DateOnly(2027, 1, 15), Assert.Single(fromDayMonth).DueDate);
        Assert.Equal(new DateOnly(2027, 1, 15), Assert.Single(guessedYear).DueDate);
        Assert.Empty(rejected);
    }

    [Fact]
    public void Apply_CountsASpan_FromTheDocumentDate_OnlyWhenTheTextNamesIt()
    {
        var span = s_payment with { Kind = DeadlineKind.Objection, Date = null, Amount = null, Relative = new RelativeSpan(1, RelativeUnit.Months) };

        var (deadlines, rejected) = Apply(span, span with { Relative = new RelativeSpan(14, RelativeUnit.Days) });

        Assert.Equal(new DateOnly(2026, 12, 1), Assert.Single(deadlines).DueDate);
        Assert.Equal([DeadlineChecks.Date], rejected);
    }

    [Fact]
    public void Apply_DropsADay_BeforeTheDocumentDate_OrLongPast()
    {
        const string text = "Rechnung vom 01.11.2026. Zahlbar bis 28.10.2026. Termin am 02.11.2026.";
        var appointment = s_payment with { Kind = DeadlineKind.Appointment, Date = new DateOnly(2026, 11, 2), Amount = null };

        var (beforeDocument, first) = DeadlineChecks.Apply(
            [s_payment with { Date = new DateOnly(2026, 10, 28), Amount = null }], text, s_document, s_documentDate, s_today, s_at);
        var (longPast, second) = DeadlineChecks.Apply([appointment], text, s_document, s_documentDate, new DateOnly(2027, 1, 2), s_at);
        var (recent, third) = DeadlineChecks.Apply([appointment], text, s_document, s_documentDate, new DateOnly(2027, 1, 1), s_at);

        Assert.Empty(beforeDocument);
        Assert.Equal([DeadlineChecks.Date], first);
        Assert.Empty(longPast);
        Assert.Equal([DeadlineChecks.Past], second);
        Assert.Single(recent);
        Assert.Empty(third);
    }

    [Fact]
    public void Apply_KeepsATime_ForAppointmentsOnly_AndAnAmountOnlyWhenWritten()
    {
        var appointment = new DeadlineCandidate(
            DeadlineKind.Appointment, new DateOnly(2026, 12, 8), null, null, null, new TimeOnly(10, 30), "Zählerablesung", null);

        var (deadlines, rejected) = Apply(
            appointment,
            s_payment with { Time = new TimeOnly(10, 30), Amount = new Money(99.99m, "EUR") });

        Assert.Equal(new TimeOnly(10, 30), deadlines[0].DueTime);
        Assert.Equal((null, null), (deadlines[1].DueTime, deadlines[1].Amount));
        Assert.Equal([DeadlineChecks.Time, DeadlineChecks.Amount], rejected);
    }

    [Fact]
    public void Apply_JoinsTheSameKindAndDay_AndTakesAtMostFive()
    {
        var bare = s_payment with { What = null, Amount = null };
        var others = Enum.GetValues<DeadlineKind>()
            .Where(kind => kind is not DeadlineKind.Payment and not DeadlineKind.Appointment)
            .Select(kind => s_payment with { Kind = kind, Amount = null });

        var (deadlines, rejected) = Apply([bare, s_payment, .. others]);

        Assert.Equal(DeadlineChecks.MaxDeadlines, deadlines.Count);
        Assert.Equal(("Rechnung bezahlen", 84.2m), (deadlines[0].What, deadlines[0].Amount?.Value));
        Assert.Equal(1, deadlines.Count(deadline => deadline.Kind == DeadlineKind.Payment));
        Assert.Empty(rejected);
    }

    [Fact]
    public void Apply_CutsALongDescription_AndDropsABlankOne()
    {
        var (deadlines, _) = Apply(
            s_payment with { What = "  " + new string('a', 100) + "  " },
            s_payment with { Kind = DeadlineKind.Other, What = "   " });

        Assert.Equal(new string('a', Deadline.MaxWhatLength), deadlines[0].What);
        Assert.Null(deadlines[1].What);
    }

    private static (IReadOnlyList<Deadline> Deadlines, IReadOnlyList<string> Rejected) Apply(params DeadlineCandidate[] candidates) =>
        DeadlineChecks.Apply(candidates, Text, s_document, s_documentDate, s_today, s_at);
}
