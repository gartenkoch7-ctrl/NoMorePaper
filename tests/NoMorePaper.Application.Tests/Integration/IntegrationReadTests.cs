using NoMorePaper.Application.Integration;
using NoMorePaper.Application.Links;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using Xunit;

namespace NoMorePaper.Application.Tests.Integration;

/// <summary>
/// <c>/api/v1/summary</c> and <c>/api/v1/deadlines</c> as use cases: the calendar rule decides what is listed,
/// titles carry only kind and correspondent, counts follow the deadlines list.
/// </summary>
public sealed class IntegrationReadTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly s_today = new(2026, 12, 2);

    private readonly FakeIntegrationQueries _queries = new();
    private readonly ApiTokenIdentity _who = new(Guid.CreateVersion7(), Guid.CreateVersion7(), IncludePrivate: false);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Deadlines_FollowTheCalendarRule_WithTitleLinkAndReminderDay()
    {
        var confirmed = Add(DeadlineKind.Payment, s_today.AddDays(10), "Stadtwerke", confirm: true, amount: new Money(84.2m, "EUR"));
        Add(DeadlineKind.Payment, s_today.AddDays(5), "Bank", confirm: false);
        var automatic = Add(DeadlineKind.Cancellation, s_today.AddDays(20), null, confirm: false);
        _queries.Settings.Add(new DeadlineKindSetting(DeadlineKind.Cancellation, DeadlineAdoption.Automatic, 14));

        var listed = await List().ListAsync(_who, Ct);

        Assert.Equal([confirmed.Id, automatic.Id], listed.Select(deadline => deadline.Id));
        Assert.Equal(
            new IntegrationDeadline(confirmed.Id, DeadlineKind.Payment, s_today.AddDays(10), null, "Zahlung: Stadtwerke",
                new Uri($"https://nomorepaper.example.ts.net/dokumente/{confirmed.DocumentId}"), s_today.AddDays(7), Confirmed: true, Overdue: false),
            listed[0]);
        Assert.Equal(("Kündigung", s_today.AddDays(6), false), (listed[1].Title, listed[1].RemindOn, listed[1].Confirmed));
    }

    [Fact]
    public async Task Deadlines_KeepOverdueOnes_DropPastAndNeverAdoptedOnes_AndLookSixtyDaysAhead()
    {
        var overdue = Add(DeadlineKind.Payment, s_today.AddDays(-30), "Stadtwerke", confirm: true);
        Add(DeadlineKind.Appointment, s_today.AddDays(-1), "Praxis", confirm: true);
        var appointmentToday = Add(DeadlineKind.Appointment, s_today, "Praxis", confirm: true, time: new TimeOnly(9, 30));
        Add(DeadlineKind.Other, s_today.AddDays(3), "Verein", confirm: true);
        _queries.Settings.Add(new DeadlineKindSetting(DeadlineKind.Other, DeadlineAdoption.Never, 3));
        var lastDay = Add(DeadlineKind.Payment, s_today.AddDays(63), "Versicherung", confirm: true);
        Add(DeadlineKind.Payment, s_today.AddDays(64), "Versicherung", confirm: true);
        var longLead = Add(DeadlineKind.Expiry, s_today.AddDays(90), "Bürgeramt", confirm: true);

        var listed = await List().ListAsync(_who, Ct);

        Assert.Equal([overdue.Id, appointmentToday.Id, lastDay.Id, longLead.Id], listed.Select(deadline => deadline.Id));
        Assert.Equal([true, false, false, false], listed.Select(deadline => deadline.Overdue));
        Assert.Equal(new TimeOnly(9, 30), listed[1].DueTime);
        Assert.Equal(s_today.AddDays(60), listed[3].RemindOn);
    }

    [Fact]
    public async Task Deadlines_WithoutAppAddress_HaveNoLink()
    {
        Add(DeadlineKind.Payment, s_today, "Stadtwerke", confirm: true);

        var listed = await new ListIntegrationDeadlines(_queries, new FakeAppLinks(null), new UtcClock(s_now), new RecordingLogger<ListIntegrationDeadlines>())
            .ListAsync(_who, Ct);

        Assert.Null(Assert.Single(listed).Link);
    }

    [Fact]
    public async Task Summary_CountsOpenAndOverdueLikeTheList_WhateverTheAdoption()
    {
        _queries.Documents = new IntegrationDocumentCounts(ToReview: 2, NewDocuments: 5);
        Add(DeadlineKind.Payment, s_today.AddDays(-1), "Stadtwerke", confirm: false);
        Add(DeadlineKind.Appointment, s_today.AddDays(-1), "Praxis", confirm: true);
        Add(DeadlineKind.Expiry, s_today, "Bürgeramt", confirm: true);
        Add(DeadlineKind.Other, s_today.AddDays(200), null, confirm: false);
        Add(DeadlineKind.Payment, s_today.AddDays(-3), "Bank", confirm: true).MarkDone(Guid.CreateVersion7(), s_now);
        _queries.Settings.Add(new DeadlineKindSetting(DeadlineKind.Other, DeadlineAdoption.Never, 3));
        var log = new RecordingLogger<GetIntegrationSummary>();

        var counts = await new GetIntegrationSummary(_queries, new UtcClock(s_now), log).GetAsync(_who, Ct);

        Assert.Equal(new IntegrationCounts(ToReview: 2, NewDocuments: 5, OpenDeadlines: 3, OverdueDeadlines: 1), counts);
        Assert.Equal(s_now.AddDays(-7), _queries.NewSince);
        Assert.Equal([5955], log.EventIds);
    }

    private ListIntegrationDeadlines List() =>
        new(_queries, new FakeAppLinks(new Uri("https://nomorepaper.example.ts.net/")), new UtcClock(s_now), new RecordingLogger<ListIntegrationDeadlines>());

    private Deadline Add(DeadlineKind kind, DateOnly due, string? correspondent, bool confirm, TimeOnly? time = null, Money? amount = null)
    {
        var deadline = Deadline.Recognize(Guid.CreateVersion7(), kind, due, time, "Etwas tun", amount, s_now.AddDays(-40));
        if (confirm)
        {
            deadline.Confirm(s_now.AddDays(-39));
        }

        _queries.Open.Add(new VisibleDeadline(deadline, correspondent));
        return deadline;
    }

    private sealed class FakeAppLinks(Uri? root) : IAppLinks
    {
        public Uri? Document(Guid id) => root is null ? null : new Uri(root, $"dokumente/{id}");
    }
}
