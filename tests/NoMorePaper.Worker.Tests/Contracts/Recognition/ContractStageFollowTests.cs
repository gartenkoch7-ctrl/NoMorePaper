using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Processing;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Worker.Tests.Deadlines;
using NoMorePaper.Worker.Tests.Persistence;
using NoMorePaper.Worker.Tests.Processing;
using Xunit;

namespace NoMorePaper.Worker.Tests.Contracts.Recognition;

/// <summary>When the contract stage follows other stages that failed, and what a text without hints leaves (M6).</summary>
[Collection(SharedPostgres.Name)]
public sealed class ContractStageFollowTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GivenUpDeadlines_StillLeadToTheContracts()
    {
        // The price letter names a day to act by, so the deadline stage asks the model (the bill alone does not).
        await using var harness = await BillAsync("contracts_after_deadlines_failed", ContractTexts.PriceLetter, ContractTexts.LetterReading);
        harness.Deadlines.Behavior = FakeDeadlineAssessor.Throws(new RecognitionException("LLM service answered 500"));
        var id = await harness.AddQueuedDocumentAsync();
        Assert.Equal(3, await harness.ProcessAllAsync());

        foreach (var minutes in new[] { 1, 6 })
        {
            harness.Time.Now = ProcessorHarness.Start.AddMinutes(minutes);
            Assert.Equal(1, await harness.ProcessAllAsync());
        }

        harness.Time.Now = ProcessorHarness.Start.AddMinutes(36);
        Assert.Equal(2, await harness.ProcessAllAsync());

        Assert.Null(await harness.JobAsync(id));
        Assert.Equal(4, harness.Deadlines.Requests.Count);
        Assert.Single(harness.Contracts.Requests);
        Assert.Null((await harness.DocumentAsync(id)).DeadlineScanAt);
        await using var db = harness.OtherWorkerContext();
        Assert.Equal(ContractState.Suggested, Assert.Single(await db.Contracts.AsNoTracking().ToListAsync(Ct)).State);
    }

    [Fact]
    public async Task AGivenUpRerun_KeepsTheHintWithItsSpecialCancellation()
    {
        await using var harness = await BillAsync("contracts_rerun_given_up", ContractTexts.PriceLetter, ContractTexts.LetterReading);
        var id = await harness.AddQueuedDocumentAsync();
        await harness.ProcessAllAsync();
        var deadline = await AlertDeadlineAsync(harness);
        Assert.NotNull(deadline);

        harness.Contracts.Behavior = FakeContractAssessor.Throws(new RecognitionException("LLM service answered 500"));
        await RequeueRecognitionAsync(harness, id);
        Assert.Equal(3, await harness.ProcessAllAsync());
        foreach (var minutes in new[] { 1, 6, 36 })
        {
            harness.Time.Now = ProcessorHarness.Start.AddMinutes(minutes);
            Assert.Equal(1, await harness.ProcessAllAsync());
        }

        Assert.Null(await harness.JobAsync(id));
        Assert.Equal(deadline, await AlertDeadlineAsync(harness));
        await using var db = harness.OtherWorkerContext();
        Assert.Equal(deadline, Assert.Single(await db.Deadlines.AsNoTracking().ToListAsync(Ct)).Id);
    }

    [Fact]
    public async Task ASpecialCancellationTheDeadlineStageFinds_StaysWhenTheContractStageNoLongerNeedsIt()
    {
        await using var harness = await BillAsync("contracts_cancellation_shared", ContractTexts.PriceLetter, ContractTexts.LetterReading);
        harness.Deadlines.Behavior = FakeDeadlineAssessor.Answers(
            new DeadlineCandidate(DeadlineKind.Cancellation, ContractTexts.CancelBy, null, null, null, null, "Sonderkündigung", null));
        var id = await harness.AddQueuedDocumentAsync();
        await harness.ProcessAllAsync();
        var deadline = await AlertDeadlineAsync(harness);
        Assert.NotNull(deadline);

        // Found again by both stages: the same deadline, hooked on the alert again.
        await RequeueRecognitionAsync(harness, id);
        await harness.ProcessAllAsync();
        Assert.Equal(deadline, await AlertDeadlineAsync(harness));

        // The contract stage reads no price change any more: the alert goes, the deadline stage's deadline stays.
        harness.Contracts.Behavior = FakeContractAssessor.Answers(ContractTexts.BillReading);
        await RequeueRecognitionAsync(harness, id);
        await harness.ProcessAllAsync();

        await using var db = harness.OtherWorkerContext();
        Assert.Equal(0, await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM contract_price_alerts").SingleAsync(Ct));
        Assert.Equal(deadline, Assert.Single(await db.Deadlines.AsNoTracking().ToListAsync(Ct)).Id);
    }

    [Fact]
    public async Task ATextThatLostItsHints_LosesTheUncheckedValues_TheSuggestionStays()
    {
        await using var harness = await BillAsync("contracts_hints_gone");
        var id = await harness.AddQueuedDocumentAsync();
        await harness.ProcessAllAsync();
        await using (var db = harness.OtherWorkerContext())
        {
            Assert.Equal(2, await db.Readings.CountAsync(Ct));
            await db.Database.ExecuteSqlAsync($"UPDATE documents SET content_text = {RecognitionStageTests.Letter} WHERE id = {id}", Ct);
        }

        await RequeueRecognitionAsync(harness, id);
        Assert.Equal(2, await harness.ProcessAllAsync());

        Assert.Null(await harness.JobAsync(id));
        Assert.Single(harness.Contracts.Requests);
        await using var check = harness.OtherWorkerContext();
        Assert.Empty(await check.Readings.ToListAsync(Ct));
        Assert.Empty(await check.Tariffs.ToListAsync(Ct));
        Assert.Single(await check.Contracts.ToListAsync(Ct));
    }

    // The alert rows are internal to Infrastructure.
    private static async Task<Guid?> AlertDeadlineAsync(ProcessorHarness harness)
    {
        await using var db = harness.OtherWorkerContext();
        return await db.Database.SqlQuery<Guid?>($"SELECT deadline_id AS \"Value\" FROM contract_price_alerts").SingleAsync(Ct);
    }

    private static async Task RequeueRecognitionAsync(ProcessorHarness harness, Guid id)
    {
        await using var scope = harness.Scopes.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<IJobQueue>().RequeueRecognitionAsync(id, Ct));
    }

    private Task<ProcessorHarness> BillAsync(string database) => BillAsync(database, ContractTexts.Bill, ContractTexts.BillReading);

    private async Task<ProcessorHarness> BillAsync(string database, string text, ContractReading reading)
    {
        var harness = await ProcessorHarness.CreateAsync(postgres, database);
        harness.Ocr.Behavior = FakeOcrEngine.Recognizes(text);
        harness.Recognizer.Answer = RecognitionStageTests.Answer with { Correspondent = ContractTexts.Provider };
        harness.Contracts.Behavior = FakeContractAssessor.Answers(reading);
        return harness;
    }
}
