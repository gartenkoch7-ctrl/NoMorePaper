using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Application.Tests.Classification;
using NoMorePaper.Application.Tests.Deadlines;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts;

/// <summary>Finding the open cancellation deadline of a contract reads the deadlines of all its documents at once (M6 review).</summary>
public sealed class ContractDeadlineLookupTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeContractStore _contracts = new();
    private readonly FakeDocumentFieldsStore _documents = new();
    private readonly FakeDeadlineStore _deadlines;
    private readonly FakeCurrentAccount _current = new();
    private readonly UtilityContract _contract;
    private readonly Deadline _deadline;

    public ContractDeadlineLookupTests()
    {
        _deadlines = new FakeDeadlineStore(_documents);
        _contract = UtilityContract.Create(_current.Id, false, Commodity.Electricity, "Stadtwerke", null, s_now);
        _contract.SetTerm(new ContractTerm(new DateOnly(2026, 1, 1), 12, 12), new NoticePeriod(1, NoticeUnit.Months), s_now);
        _contracts.Add(_contract);
        var last = _contract.NextCancellation(DateOnly.FromDateTime(s_now.UtcDateTime))!.LastDay;
        var first = _documents.Add(_current.Id, isPrivate: false);
        var second = _documents.Add(_current.Id, isPrivate: false);
        _contracts.Documents.Add(new ContractDocumentView(first.Id, "A", s_now, false));
        _contracts.Documents.Add(new ContractDocumentView(second.Id, "B", s_now, false));
        _deadline = Deadline.Recognize(second.Id, DeadlineKind.Cancellation, last, null, "Kündigung", null, s_now);
        _deadlines.Deadlines.Add(_deadline);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetContract_FindsTheDeadlineOnAnyDocument_WithOneRead()
    {
        var detail = await new GetContract(_contracts, _deadlines, _current, new FixedClock(s_now)).GetAsync(_contract.Id, Ct);

        Assert.Equal((_deadline.Id, 1), (detail!.CancellationDeadlineId, _deadlines.ForDocumentsCalls));
    }

    [Theory]
    [InlineData(90, true)]
    [InlineData(91, false)]
    public async Task GetContract_ShowsThePriceHint_UntilNinetyDaysAfterTheNewPricesApply(int daysSince, bool shown)
    {
        var effective = DateOnly.FromDateTime(s_now.UtcDateTime).AddDays(-daysSince);
        _contracts.PriceAlert = new PriceAlertView(Guid.CreateVersion7(), _contract.Id, effective, 0.3m, 0.4m, null, null, null, "EUR", null, null);

        var detail = await new GetContract(_contracts, _deadlines, _current, new FixedClock(s_now)).GetAsync(_contract.Id, Ct);

        Assert.Equal(shown, detail!.PriceAlert is not null);
    }

    [Fact]
    public async Task SetCancellationDeadline_AnswersWithTheOpenOne_AfterOneRead_AndAddsNothing()
    {
        var set = new SetCancellationDeadline(
            _contracts,
            new ContractGuard(_contracts, _current, new RecordingLogger<ContractGuard>()),
            _deadlines,
            _documents,
            _current,
            new FixedClock(s_now),
            new RecordingLogger<SetCancellationDeadline>());

        var answer = await set.SetAsync(_contract.Id, Ct);

        Assert.Equal((ChangeOutcome.Changed, _deadline.Id, 1, 1), (answer.Outcome, answer.Deadline!.Deadline.Id, _deadlines.ForDocumentsCalls, _deadlines.Deadlines.Count));
    }
}
