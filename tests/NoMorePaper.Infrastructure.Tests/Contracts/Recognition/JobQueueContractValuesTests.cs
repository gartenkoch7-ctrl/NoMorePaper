using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Processing;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Contracts.Recognition.ContractQueueSetup;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>How a bill's meter values meet values of other sources in the contract stage (M6 review, ADR-0029).</summary>
[Collection(SharedPostgres.Name)]
public sealed class JobQueueContractValuesTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ABillThatDiffersMuchFromAWeakerValue_LeavesThatValueInPlace_Marked()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_values_differ");
        var id = await ContractJobAsync(data, isPrivate: false);
        var contract = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: false);
        var end = Bill.Expected.PeriodEnd!.Value;
        await AddReadingAsync(data, contract.Id, end, 20000m);

        await RunAsync(data, id);

        // A bill's row that needs review is deleted by the next run of its bill: the weaker value must survive that.
        await using var check = data.Context();
        var kept = await check.Readings.AsNoTracking().SingleAsync(reading => reading.Day == end, Ct);
        Assert.Equal((20000m, ReadingSource.HomeAssistant, true, (Guid?)null), (kept.Value, kept.Source, kept.NeedsReview, kept.DocumentId));
    }

    [Fact]
    public async Task ABillThatAgreesWithAWeakerValue_ConfirmsItAndLeavesItsSource_SoARunAgainKeepsIt()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_values_agree");
        var id = await ContractJobAsync(data, isPrivate: false);
        var contract = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: false);
        var end = Bill.Expected.PeriodEnd!.Value;
        await AddReadingAsync(data, contract.Id, end, 26101.6m);
        await RunAsync(data, id);
        await ContractJobAgainAsync(data, id);

        await RunAsync(data, id);

        await using var check = data.Context();
        var taken = await check.Readings.AsNoTracking().SingleAsync(reading => reading.Day == end, Ct);
        Assert.Equal((ReadingSource.HomeAssistant, false, (Guid?)null), (taken.Source, taken.NeedsReview, taken.DocumentId));
    }

    private static async Task AddReadingAsync(QueueDatabase data, Guid contractId, DateOnly day, decimal value)
    {
        await using var db = data.Context();
        var meter = await db.Meters.SingleAsync(candidate => candidate.ContractId == contractId, Ct);
        db.Readings.Add(Reading.Record(meter.Id, day, value, ReadingSource.HomeAssistant, null, Start));
        await db.SaveChangesAsync(Ct);
    }

    private static async Task ContractJobAgainAsync(QueueDatabase data, Guid id)
    {
        await using var db = data.Context();
        var stage = nameof(JobStage.Contracts);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO processing_jobs (document_id, stage, priority, attempt, next_attempt_at) VALUES ({id}, {stage}, 0, 0, {Start})", Ct);
    }

    private static async Task RunAsync(QueueDatabase data, Guid id)
    {
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await queue.ReadContractContextAsync(claim, Ct))!;
        var plan = Plan(Bill.Expected, context, new ContractMatch(Assert.Single(context.Candidates), false, "contract-number"), id);
        Assert.Equal(ContractsCommit.Done, await queue.CompleteContractsAsync(claim, plan, Ct));
    }
}
