using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Processing;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Contracts.Recognition.ContractQueueSetup;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>The lock order document, contract, link (M6 review): the stage waits for a discard that holds the contract, it never takes the link first.</summary>
[Collection(SharedPostgres.Name)]
public sealed class ContractLockOrderTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheStage_WaitsForTheContractRowBeforeItTouchesTheLink()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_contracts_lock_order");
        var id = await ContractJobAsync(data, isPrivate: false);
        var contract = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: false);
        await using (var link = data.Context())
        {
            await link.Database.ExecuteSqlAsync(
                $"INSERT INTO contract_documents (document_id, contract_id, suggested, linked_at) VALUES ({id}, {contract.Id}, true, {Start})", Ct);
        }

        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await queue.ReadContractContextAsync(claim, Ct))!;
        var plan = Plan(Bill.Expected, context, new ContractMatch(Assert.Single(context.Candidates), false, "contract-number"), id);

        await using var holder = data.Context();
        var transaction = await holder.Database.BeginTransactionAsync(Ct);
        await using (transaction.ConfigureAwait(false))
        {
            // A discard holds the contract and is about to delete its links.
            await holder.Database.ExecuteSqlAsync($"SELECT 1 FROM contracts WHERE id = {contract.Id} FOR UPDATE", Ct);
            var stage = queue.CompleteContractsAsync(claim, plan, Ct);

            await WaitUntilABackendWaitsForALockAsync(data);
            Assert.False(stage.IsCompleted);

            // The discard deletes the link now: were the stage holding the link while waiting for the contract, this would
            // be a deadlock (Postgres aborts one side after a second) instead of a plain delete.
            var deleted = await holder.Database.ExecuteSqlAsync($"DELETE FROM contract_documents WHERE document_id = {id}", Ct);
            Assert.Equal(1, deleted);

            await transaction.CommitAsync(Ct);
            Assert.Equal(ContractsCommit.Changed, await stage.WaitAsync(TimeSpan.FromSeconds(30), Ct));
        }
    }

    // The stage is certainly blocked on the contract row once its backend shows a lock wait; a fixed delay would only guess.
    private static async Task WaitUntilABackendWaitsForALockAsync(QueueDatabase data)
    {
        await using var probe = data.Context();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var waiting = await probe.Database.SqlQuery<int>(
                $"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                .SingleAsync(Ct);
            if (waiting > 0)
            {
                return;
            }

            Assert.True(DateTime.UtcNow < deadline, "The stage never waited for the contract's lock.");
            await Task.Delay(50, Ct);
        }
    }
}
