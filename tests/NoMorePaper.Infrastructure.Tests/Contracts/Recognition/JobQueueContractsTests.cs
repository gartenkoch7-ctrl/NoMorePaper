using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Processing;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Contracts.Recognition.ContractQueueSetup;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>The contract stage in the queue (M6): what it reads and how it writes the plan.</summary>
[Collection(SharedPostgres.Name)]
public sealed class JobQueueContractsTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task APlanForAnotherPrivacy_IsNotTaken_AndTheJobIsDueAgain()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_contracts_changed");
        var id = await ContractJobAsync(data, isPrivate: false);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await queue.ReadContractContextAsync(claim, Ct))!;
        var plan = Plan(Bill.Expected, context, new ContractMatch(null, true, "new"), id);
        await using (var other = data.Context())
        {
            await other.Database.ExecuteSqlAsync($"UPDATE documents SET is_private = true WHERE id = {id}", Ct);
        }

        Assert.Equal(ContractsCommit.Changed, await queue.CompleteContractsAsync(claim, plan, Ct));

        var job = await data.JobAsync(id);
        Assert.Equal((JobStage.Contracts, 0, (Guid?)null, (DateTimeOffset?)null), (job!.Stage, job.Attempt, job.ClaimId, job.LockedUntil));
        await using var check = data.Context();
        Assert.Empty(await check.Contracts.ToListAsync(Ct));
    }

    [Fact]
    public async Task ACheckedTariffAndAStrongerReading_Stay_AWeakerReadingThatAgrees_IsConfirmedAndKeepsItsSource()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_contracts_values");
        var id = await ContractJobAsync(data, isPrivate: false);
        var contract = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: false);
        var start = Bill.Expected.PeriodStart!.Value;
        var end = Bill.Expected.PeriodEnd!.Value;
        await using (var setup = data.Context())
        {
            var meter = await setup.Meters.SingleAsync(candidate => candidate.ContractId == contract.Id, Ct);
            var prices = new TariffPrices(new PriceComponent(0.30m, PriceBasis.PerUnit), new PriceComponent(12m, PriceBasis.PerMonth), "EUR", true, 0.19m);
            setup.Tariffs.Add(Tariff.Create(contract.Id, Commodity.Electricity, start, null, Unit.KilowattHour, prices, null, null, Start));
            setup.Readings.Add(Reading.Record(meter.Id, start, 23000m, ReadingSource.Manual, null, Start));
            setup.Readings.Add(Reading.Record(meter.Id, end, 26101.6m, ReadingSource.HomeAssistant, null, Start));
            await setup.SaveChangesAsync(Ct);
        }

        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await queue.ReadContractContextAsync(claim, Ct))!;
        var candidate = Assert.Single(context.Candidates);
        Assert.Single(candidate.Tariffs);
        var plan = Plan(Bill.Expected, context, new ContractMatch(candidate, false, "contract-number"), id);

        Assert.Equal(ContractsCommit.Done, await queue.CompleteContractsAsync(claim, plan, Ct));

        await using var check = data.Context();
        var tariff = Assert.Single(await check.Tariffs.AsNoTracking().ToListAsync(Ct));
        Assert.Equal((0.30m, false, (Guid?)null), (tariff.WorkingPrice.Amount, tariff.NeedsReview, tariff.DocumentId));
        var readings = await check.Readings.AsNoTracking().OrderBy(reading => reading.Day).ToListAsync(Ct);
        Assert.Equal(
            [(start, 23000m, ReadingSource.Manual, true, (Guid?)null), (end, 26101.6m, ReadingSource.HomeAssistant, false, (Guid?)null)],
            readings.Select(reading => (reading.Day, reading.Value, reading.Source, reading.NeedsReview, reading.DocumentId)));
        Assert.Null(await data.JobAsync(id));
    }

    [Fact]
    public async Task AnotherBillsCheckedReading_StaysAsChecked()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_contracts_two_bills");
        var id = await ContractJobAsync(data, isPrivate: false);
        var earlierBill = await data.AddRecognitionJobAsync(Start.AddDays(30));
        var contract = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: false);
        var end = Bill.Expected.PeriodEnd!.Value;
        await using (var setup = data.Context())
        {
            var meter = await setup.Meters.SingleAsync(candidate => candidate.ContractId == contract.Id, Ct);
            setup.Readings.Add(Reading.Record(meter.Id, end, 25000m, ReadingSource.Invoice, earlierBill, Start));
            await setup.SaveChangesAsync(Ct);
            await setup.Database.ExecuteSqlRawAsync("UPDATE readings SET needs_review = false", Ct);
        }

        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await queue.ReadContractContextAsync(claim, Ct))!;
        var plan = Plan(Bill.Expected, context, new ContractMatch(Assert.Single(context.Candidates), false, "contract-number"), id);

        Assert.Equal(ContractsCommit.Done, await queue.CompleteContractsAsync(claim, plan, Ct));

        await using var check = data.Context();
        var kept = await check.Readings.AsNoTracking().SingleAsync(reading => reading.Day == end, Ct);
        Assert.Equal((25000m, ReadingSource.Invoice, false, (Guid?)earlierBill), (kept.Value, kept.Source, kept.NeedsReview, kept.DocumentId));
    }

    [Fact]
    public async Task AContractDiscardedSinceThePlan_IsNotWrittenTo()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_contracts_discarded");
        var id = await ContractJobAsync(data, isPrivate: false);
        var contract = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: false);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await queue.ReadContractContextAsync(claim, Ct))!;
        var plan = Plan(Bill.Expected, context, new ContractMatch(Assert.Single(context.Candidates), false, "contract-number"), id);
        await using (var other = data.Context())
        {
            await other.Database.ExecuteSqlAsync($"DELETE FROM contracts WHERE id = {contract.Id}", Ct);
        }

        Assert.Equal(ContractsCommit.Changed, await queue.CompleteContractsAsync(claim, plan, Ct));

        await using var check = data.Context();
        Assert.Empty(await check.Tariffs.ToListAsync(Ct));
        Assert.Empty(await check.Readings.ToListAsync(Ct));
        var job = await data.JobAsync(id);
        Assert.Equal((JobStage.Contracts, 0, (Guid?)null), (job!.Stage, job.Attempt, job.ClaimId));
    }

    [Fact]
    public async Task AnEdit_TakesOverAWaitingContractStage()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_contracts_edit");
        var id = await ContractJobAsync(data, isPrivate: false);
        await using var db = data.Context();

        Assert.True(await data.Queue(db).EnqueueEditAsync(id, recognizeAfter: false, Ct));

        Assert.Equal(JobStage.Edit, (await data.JobAsync(id))!.Stage);
    }
}
