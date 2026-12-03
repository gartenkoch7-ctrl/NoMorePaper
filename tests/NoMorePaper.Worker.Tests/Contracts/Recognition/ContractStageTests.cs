using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Processing;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Contracts;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Worker.Tests.Persistence;
using NoMorePaper.Worker.Tests.Processing;
using Xunit;

namespace NoMorePaper.Worker.Tests.Contracts.Recognition;

/// <summary>The contract stage after the deadlines, with a fake LLM on a real database (M6, ADR-0029).</summary>
[Collection(SharedPostgres.Name)]
public sealed class ContractStageTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ABillWithoutContract_SuggestsOne_ThatTheContractListShows()
    {
        await using var harness = await HarnessAsync("contracts_suggest", ContractTexts.Bill, ContractTexts.BillReading);
        var id = await harness.AddQueuedDocumentAsync();

        Assert.Equal(4, await harness.ProcessAllAsync());

        Assert.Null(await harness.JobAsync(id));
        var request = Assert.Single(harness.Contracts.Requests);
        Assert.Contains("Zählerstand", request.Excerpts, StringComparison.Ordinal);
        await using var db = harness.OtherWorkerContext();
        var store = new EfContractStore(db);
        var bundle = Assert.Single(await store.ListVisibleAsync(ProcessorHarness.Owner, Ct));
        Assert.Equal(
            (ContractState.Suggested, Commodity.Electricity, ContractTexts.Provider, "VN 4711 0815", false),
            (bundle.Contract.State, bundle.Contract.Commodity, bundle.Contract.Provider, bundle.Contract.ContractNumber, bundle.Contract.IsPrivate));
        Assert.Equal(("1ESY 1160 0123 45", Unit.KilowattHour), (bundle.Meter!.Number, bundle.Meter.Unit));
        var tariff = Assert.Single(bundle.Tariffs);
        Assert.Equal(
            (ContractTexts.PeriodStart, (DateOnly?)null, 0.312m, 12.5m, PriceBasis.PerMonth, true, true, (Guid?)id),
            (tariff.ValidFrom, tariff.ValidTo, tariff.WorkingPrice.Amount, tariff.BasePrice.Amount, tariff.BasePrice.Basis, tariff.IncludesVat, tariff.NeedsReview, tariff.DocumentId));
        Assert.Equal(
            [(ContractTexts.PeriodStart, 12345m, ReadingSource.Invoice, true), (ContractTexts.PeriodEnd, 15595m, ReadingSource.Invoice, true)],
            bundle.Readings.OrderBy(reading => reading.Day).Select(reading => (reading.Day, reading.Value, reading.Source, reading.NeedsReview)));
        var link = Assert.Single(await store.DocumentsAsync(bundle.Contract.Id, ProcessorHarness.Owner, Ct));
        Assert.Equal((id, true), (link.DocumentId, link.Suggested));
    }

    [Fact]
    public async Task ABill_GoesToTheContractWithItsNumber()
    {
        await using var harness = await HarnessAsync("contracts_by_number", ContractTexts.Bill, ContractTexts.BillReading);
        var contract = await AddContractAsync(harness, "Musterstadt Energie", "VN-4711-0815", isPrivate: false);
        var id = await harness.AddQueuedDocumentAsync();

        await harness.ProcessAllAsync();

        await using var db = harness.OtherWorkerContext();
        Assert.Equal(contract.Id, Assert.Single(await db.Contracts.Select(other => other.Id).ToListAsync(Ct)));
        var link = Assert.Single(await new EfContractStore(db).DocumentsAsync(contract.Id, ProcessorHarness.Owner, Ct));
        Assert.Equal((id, true), (link.DocumentId, link.Suggested));
        Assert.Equal(2, await db.Readings.CountAsync(reading => reading.DocumentId == id && reading.NeedsReview, Ct));
    }

    [Fact]
    public async Task APrivateBill_IsNeverPutOnASharedContract()
    {
        await using var harness = await HarnessAsync("contracts_private", ContractTexts.Bill, ContractTexts.BillReading);
        var shared = await AddContractAsync(harness, ContractTexts.Provider, "VN 4711 0815", isPrivate: false);
        await harness.AddQueuedDocumentAsync(isPrivate: true);

        await harness.ProcessAllAsync();

        await using var db = harness.OtherWorkerContext();
        var suggested = Assert.Single(await db.Contracts.AsNoTracking().Where(contract => contract.Id != shared.Id).ToListAsync(Ct));
        Assert.Equal((ContractState.Suggested, true), (suggested.State, suggested.IsPrivate));
        Assert.Empty(await new EfContractStore(db).DocumentsAsync(shared.Id, ProcessorHarness.Owner, Ct));
    }

    [Fact]
    public async Task APriceIncrease_GivesOneHintAndOneSpecialCancellation_AlsoWhenReadAgain()
    {
        await using var harness = await HarnessAsync("contracts_increase", ContractTexts.PriceLetter, ContractTexts.LetterReading);
        var contract = await AddContractAsync(harness, ContractTexts.Provider, "VN 4711 0815", isPrivate: false);
        var id = await harness.AddQueuedDocumentAsync();
        await harness.ProcessAllAsync();

        await RequeueRecognitionAsync(harness, id);
        Assert.Equal(3, await harness.ProcessAllAsync());

        await using var db = harness.OtherWorkerContext();
        var alert = await new EfContractStore(db).OpenPriceAlertAsync(contract.Id, Ct);
        Assert.Equal(
            (ContractTexts.NewPricesFrom, 0.312m, 0.359m, 12.5m, 13.9m, (PriceBasis?)PriceBasis.PerMonth, (Guid?)id),
            (alert!.EffectiveFrom, alert.OldWorkingPrice, alert.NewWorkingPrice, alert.OldBasePrice, alert.NewBasePrice, alert.BaseBasis, alert.DocumentId));
        Assert.Equal(1, await AlertCountAsync(db));
        var deadline = Assert.Single(await db.Deadlines.AsNoTracking().Where(deadline => deadline.DocumentId == id).ToListAsync(Ct));
        Assert.Equal((alert.DeadlineId, DeadlineKind.Cancellation, ContractTexts.CancelBy, ContractPlanner.SpecialCancellationWhat), ((Guid?)deadline.Id, deadline.Kind, deadline.DueDate, deadline.What));
        var tariff = Assert.Single(await db.Tariffs.AsNoTracking().ToListAsync(Ct));
        Assert.Equal((ContractTexts.NewPricesFrom, true), (tariff.ValidFrom, tariff.NeedsReview));
    }

    [Fact]
    public async Task ADismissedHint_DoesNotComeBack_ButTheDeadlineStays()
    {
        await using var harness = await HarnessAsync("contracts_dismissed", ContractTexts.PriceLetter, ContractTexts.LetterReading);
        var contract = await AddContractAsync(harness, ContractTexts.Provider, "VN 4711 0815", isPrivate: false);
        var id = await harness.AddQueuedDocumentAsync();
        await harness.ProcessAllAsync();
        Guid deadlineBefore;
        await using (var db = harness.OtherWorkerContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE contract_price_alerts SET dismissed_at = {ProcessorHarness.Start}", Ct);
            deadlineBefore = (await db.Deadlines.AsNoTracking().SingleAsync(Ct)).Id;
        }

        await RequeueRecognitionAsync(harness, id);
        await harness.ProcessAllAsync();

        await using var check = harness.OtherWorkerContext();
        Assert.Null(await new EfContractStore(check).OpenPriceAlertAsync(contract.Id, Ct));
        Assert.Equal(1, await AlertCountAsync(check));
        var deadline = Assert.Single(await check.Deadlines.AsNoTracking().ToListAsync(Ct));

        // The same deadline, not a new one each run: a new one would be a new calendar entry every time (M6 review).
        Assert.Equal((ContractTexts.CancelBy, deadlineBefore), (deadline.DueDate, deadline.Id));
    }

    [Fact]
    public async Task ATextWithoutUtilityTerms_NeverReachesTheStage()
    {
        await using var harness = await HarnessAsync("contracts_no_hints", RecognitionStageTests.Letter, ContractTexts.BillReading);
        var id = await harness.AddQueuedDocumentAsync();

        Assert.Equal(3, await harness.ProcessAllAsync());

        Assert.Empty(harness.Contracts.Requests);
        Assert.Null(await harness.JobAsync(id));
        await using var db = harness.OtherWorkerContext();
        Assert.Empty(await db.Contracts.ToListAsync(Ct));
    }

    [Fact]
    public async Task ABusyModel_HandsTheJobBack_WithoutCountingTheAttempt()
    {
        await using var harness = await HarnessAsync("contracts_busy", ContractTexts.Bill, ContractTexts.BillReading);
        harness.Contracts.Behavior = FakeContractAssessor.Throws(new LlmBusyException());
        var id = await harness.AddQueuedDocumentAsync();
        for (var step = 0; step < 4; step++)
        {
            Assert.True(await harness.Processor.ProcessNextAsync(Ct));
        }

        var job = await harness.JobAsync(id);
        Assert.Equal((JobStage.Contracts, 0, (Guid?)null), (job!.Stage, job.Attempt, job.ClaimId));
        Assert.Single(harness.Contracts.Requests);
    }

    [Fact]
    public async Task FailedAttempts_AreRetried_ThenTheStageGivesUp_AndTheDocumentStaysDone()
    {
        await using var harness = await HarnessAsync("contracts_give_up", ContractTexts.Bill, ContractTexts.BillReading);
        harness.Contracts.Behavior = FakeContractAssessor.Throws(new RecognitionException("LLM service answered 500"));
        var id = await harness.AddQueuedDocumentAsync();

        Assert.Equal(4, await harness.ProcessAllAsync());
        var job = await harness.JobAsync(id);
        Assert.Equal((JobStage.Contracts, 1, "RecognitionException: LLM service answered 500"), (job!.Stage, job.Attempt, job.LastError));

        foreach (var minutes in new[] { 1, 6, 36 })
        {
            harness.Time.Now = ProcessorHarness.Start.AddMinutes(minutes);
            Assert.Equal(1, await harness.ProcessAllAsync());
        }

        Assert.Null(await harness.JobAsync(id));
        Assert.Equal(ProcessingState.Done, (await harness.DocumentAsync(id)).State);
        Assert.Equal(4, harness.Contracts.Requests.Count);
    }

    // OCR reads the text, recognition names sender and date, the contract model answers with the reading.
    private async Task<ProcessorHarness> HarnessAsync(string database, string text, ContractReading reading)
    {
        var harness = await ProcessorHarness.CreateAsync(postgres, database);
        harness.Ocr.Behavior = FakeOcrEngine.Recognizes(text);
        harness.Recognizer.Answer = RecognitionStageTests.Answer with { Correspondent = ContractTexts.Provider };
        harness.Contracts.Behavior = FakeContractAssessor.Answers(reading);
        return harness;
    }

    private static async Task<UtilityContract> AddContractAsync(ProcessorHarness harness, string provider, string number, bool isPrivate)
    {
        await using var db = harness.OtherWorkerContext();
        var contract = UtilityContract.Create(ProcessorHarness.Owner, isPrivate, Commodity.Electricity, provider, number, ProcessorHarness.Start);
        db.Contracts.Add(contract);
        db.Meters.Add(Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, ProcessorHarness.Start));
        await db.SaveChangesAsync(Ct);
        return contract;
    }

    // The alert rows are internal to Infrastructure; dismissed ones count too.
    private static Task<int> AlertCountAsync(AppDbContext db) =>
        db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM contract_price_alerts").SingleAsync(Ct);

    private static async Task RequeueRecognitionAsync(ProcessorHarness harness, Guid id)
    {
        await using var scope = harness.Scopes.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<IJobQueue>().RequeueRecognitionAsync(id, Ct));
    }
}
