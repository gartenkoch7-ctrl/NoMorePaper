using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Processing;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Contracts.Recognition.ContractQueueSetup;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>Which contracts a document's values may go to in the contract stage (M6, ADR-0023).</summary>
[Collection(SharedPostgres.Name)]
public sealed class JobQueueContractsPrivacyTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheContext_HoldsOnlyTheContractsTheDocumentMayGoTo()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_contracts_context");
        var id = await ContractJobAsync(data, isPrivate: true);
        var other = Guid.CreateVersion7();
        var ownPrivate = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: true);
        await AddContractAsync(data, QueueDatabase.Owner, isPrivate: false);
        await AddContractAsync(data, other, isPrivate: true);
        var othersShared = await AddContractAsync(data, other, isPrivate: false);

        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var asPrivate = (await queue.ReadContractContextAsync(claim, Ct))!;
        await db.Database.ExecuteSqlAsync($"UPDATE documents SET is_private = false WHERE id = {id}", Ct);
        var asShared = (await queue.ReadContractContextAsync(claim, Ct))!;

        Assert.Equal((QueueDatabase.Owner, true, (Guid?)null), (asPrivate.OwnerId, asPrivate.IsPrivate, asPrivate.LinkedContractId));
        Assert.Equal([ownPrivate.Id], asPrivate.Candidates.Select(candidate => candidate.Id));
        Assert.Equal((Unit?)Unit.KilowattHour, asPrivate.Candidates[0].MeterUnit);
        Assert.Equal(3, asShared.Candidates.Count);
        Assert.Contains(othersShared.Id, asShared.Candidates.Select(candidate => candidate.Id));
    }

    [Fact]
    public async Task APrivateDocument_LinkedToASharedContract_BringsNoValuesToIt()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_contracts_private_link");
        var id = await ContractJobAsync(data, isPrivate: true);
        var shared = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: false);
        await using (var setup = data.Context())
        {
            await setup.Database.ExecuteSqlAsync(
                $"INSERT INTO contract_documents (document_id, contract_id, suggested, linked_at) VALUES ({id}, {shared.Id}, false, {Start})", Ct);
        }

        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await queue.ReadContractContextAsync(claim, Ct))!;

        Assert.Equal(shared.Id, context.LinkedContractId);
        Assert.Empty(context.Candidates);
        var match = ContractMatcher.Match(Bill.Expected, context);
        Assert.Null(match.Contract);
        Assert.False(match.Found);
    }

    [Fact]
    public async Task AContractSharedSinceThePlan_GetsNoValuesOfAPrivateDocument()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_contracts_shared_since");
        var id = await ContractJobAsync(data, isPrivate: true);
        var contract = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: true);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await queue.ReadContractContextAsync(claim, Ct))!;
        var plan = Plan(Bill.Expected, context, new ContractMatch(Assert.Single(context.Candidates), false, "contract-number"), id);
        await using (var other = data.Context())
        {
            await other.Database.ExecuteSqlAsync($"UPDATE contracts SET is_private = false WHERE id = {contract.Id}", Ct);
        }

        Assert.Equal(ContractsCommit.Changed, await queue.CompleteContractsAsync(claim, plan, Ct));

        await using var check = data.Context();
        Assert.Empty(await check.Tariffs.ToListAsync(Ct));
        Assert.Empty(await check.Readings.ToListAsync(Ct));
        Assert.Equal(JobStage.Contracts, (await data.JobAsync(id))!.Stage);
    }
}
