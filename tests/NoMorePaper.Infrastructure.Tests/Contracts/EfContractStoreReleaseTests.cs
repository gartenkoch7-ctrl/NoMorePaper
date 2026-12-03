using Microsoft.EntityFrameworkCore;
using NoMorePaper.Infrastructure.Contracts;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Contracts.Recognition.ContractQueueSetup;

namespace NoMorePaper.Infrastructure.Tests.Contracts;

/// <summary>A document that changes hands leaves the previous owner's contract, and a check racing a new run is answered, not thrown (M6 review).</summary>
[Collection(SharedPostgres.Name)]
public sealed class EfContractStoreReleaseTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Release_DropsTheLinkAndTheUncheckedFindings_ButMakesNoBlock_AndForgetsTheDocumentOfCheckedValues()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_release");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE tariffs SET needs_review = false", Ct);
        }

        await using (var db = data.Context())
        {
            var store = new EfContractStore(db);
            Assert.True(await store.ReleaseDocumentAsync(setup.DocumentId, documentIsShared: false, Ct));
            await store.SaveAsync(Ct);
        }

        Assert.Equal((1, 0, 0, 0, false, false), await setup.CountsAsync(data));
        await using var again = data.Context();
        Assert.Equal(0, await again.Tariffs.CountAsync(tariff => tariff.DocumentId != null, Ct));
        Assert.False(await new EfContractStore(again).ReleaseDocumentAsync(setup.DocumentId, documentIsShared: false, Ct));
    }

    [Fact]
    public async Task Release_OfASharedDocumentOnASharedContract_ChangesNothing_ButAPrivateContractStillLetsGo()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_release_shared");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            Assert.False(await new EfContractStore(db).ReleaseDocumentAsync(setup.DocumentId, documentIsShared: true, Ct));
        }

        Assert.Equal((1, 1, 1, 1, true, false), await setup.CountsAsync(data));
        await using (var db = data.Context())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE contracts SET is_private = true WHERE id = {setup.Contract.Id}", Ct);
            Assert.True(await new EfContractStore(db).ReleaseDocumentAsync(setup.DocumentId, documentIsShared: true, Ct));
        }

        Assert.False((await setup.CountsAsync(data)).Linked);
    }

    [Fact]
    public async Task Release_DropsASuggestionOnlyThisDocumentMade_ButKeepsAnActiveContract()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_release_suggestion");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE contracts SET state = 'Suggested' WHERE id = {setup.Contract.Id}", Ct);
            await db.Database.ExecuteSqlAsync($"UPDATE contract_price_alerts SET dismissed_at = {Start}", Ct);
            var store = new EfContractStore(db);
            Assert.True(await store.ReleaseDocumentAsync(setup.DocumentId, documentIsShared: false, Ct));
            await store.SaveAsync(Ct);
        }

        // Also the special cancellation of a hidden alert goes: the foreign key would only have let it go.
        await using var check = data.Context();
        Assert.False(await check.Contracts.AnyAsync(Ct));
        Assert.False(await check.Meters.AnyAsync(Ct));
        Assert.False(await check.Deadlines.AnyAsync(Ct));
    }

    [Fact]
    public async Task Release_ForgetsTheDocumentOfADismissedPriceAlert_AndKeepsTheAlert()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_release_alert");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE contract_price_alerts SET dismissed_at = {Start}", Ct);
            var store = new EfContractStore(db);
            Assert.True(await store.ReleaseDocumentAsync(setup.DocumentId, documentIsShared: false, Ct));
            await store.SaveAsync(Ct);
        }

        // The dismissed alert is history of the contract, but must not name a document its owner may not see.
        await using var check = data.Context();
        Assert.Equal(1, await check.Database.SqlQuery<int>(
            $"SELECT count(*)::int AS \"Value\" FROM contract_price_alerts WHERE document_id IS NULL AND dismissed_at IS NOT NULL").SingleAsync(Ct));
        Assert.Equal(1, await check.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM contract_price_alerts").SingleAsync(Ct));
    }

    [Fact]
    public async Task Release_KeepsASuggestionWithACheckedValue_AndLetsGoOfTheDocument()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_release_checked");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE contracts SET state = 'Suggested' WHERE id = {setup.Contract.Id}", Ct);
            await db.Database.ExecuteSqlAsync($"UPDATE tariffs SET needs_review = false", Ct);
            var store = new EfContractStore(db);
            Assert.True(await store.ReleaseDocumentAsync(setup.DocumentId, documentIsShared: false, Ct));
            await store.SaveAsync(Ct);
        }

        await using var check = data.Context();
        Assert.True(await check.Contracts.AnyAsync(Ct));
        Assert.Null((await check.Tariffs.AsNoTracking().SingleAsync(Ct)).DocumentId);
        Assert.False((await setup.CountsAsync(data)).Linked);
    }

    [Fact]
    public async Task ALinkThatFails_KeepsTheBlock_AndASaveAfterADiscardNeedsSaveAsync()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_link_fails");
        var setup = await ContractFindingsSetup.CreateAsync(data, linked: false);
        await using var db = data.Context();
        await db.Database.ExecuteSqlAsync($"INSERT INTO contract_link_blocks (document_id, blocked_at) VALUES ({setup.DocumentId}, now())", Ct);
        var store = new EfContractStore(db);

        // The contract does not exist (as when it is discarded at that moment): the foreign key refuses the link.
        await store.LinkDocumentAsync(Guid.CreateVersion7(), setup.DocumentId, QueueDatabase.Owner, Start, Ct);

        Assert.True((await setup.CountsAsync(data)).Blocked);
        var contract = (await store.FindAsync(setup.Contract.Id, QueueDatabase.Owner, Ct))!;
        await store.RemoveAsync(contract, Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.TrySaveAsync(Ct));
    }

    [Fact]
    public async Task Release_KeepsASuggestionAnotherDocumentStillBelongsTo()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_release_other_document");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        var other = await ContractJobAsync(data, isPrivate: false);
        await using (var db = data.Context())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE contracts SET state = 'Suggested' WHERE id = {setup.Contract.Id}", Ct);
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO contract_documents (document_id, contract_id, suggested, linked_at) VALUES ({other}, {setup.Contract.Id}, true, {Start})", Ct);
            Assert.True(await new EfContractStore(db).ReleaseDocumentAsync(setup.DocumentId, documentIsShared: false, Ct));
        }

        await using var check = data.Context();
        Assert.True(await check.Contracts.AnyAsync(Ct));
    }

    [Fact]
    public async Task Release_InAnOpenTransaction_IsTakenBackWithTheRollback()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_release_rollback");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            var transaction = await db.Database.BeginTransactionAsync(Ct);
            await using (transaction.ConfigureAwait(false))
            {
                Assert.True(await new EfContractStore(db).ReleaseDocumentAsync(setup.DocumentId, documentIsShared: false, Ct));
                await transaction.RollbackAsync(Ct);
            }
        }

        Assert.Equal((1, 1, 1, 1, true, false), await setup.CountsAsync(data));
    }

    [Fact]
    public async Task ACheck_OfAValueANewRunReplaced_IsAnsweredAsLost_NotThrown()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_check_lost");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using var db = data.Context();
        var store = new EfContractStore(db);
        var tariff = (await store.FindTariffAsync(setup.Contract.Id, (await db.Tariffs.AsNoTracking().SingleAsync(Ct)).Id, Ct))!;
        tariff.Confirm(Start);

        // The stage of the document replaces its unchecked values between the read and the save.
        await using (var other = data.Context())
        {
            await other.Database.ExecuteSqlAsync($"DELETE FROM tariffs", Ct);
        }

        Assert.False(await store.TrySaveAsync(Ct));
    }
}
