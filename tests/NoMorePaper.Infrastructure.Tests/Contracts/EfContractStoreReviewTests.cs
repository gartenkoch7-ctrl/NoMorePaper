using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Processing;
using NoMorePaper.Infrastructure.Contracts;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Contracts.Recognition.ContractQueueSetup;

namespace NoMorePaper.Infrastructure.Tests.Contracts;

/// <summary>Taking a document off a contract, discarding a suggestion, and the values a person checks or hides (M6 review).</summary>
[Collection(SharedPostgres.Name)]
public sealed class EfContractStoreReviewTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Unlink_TakesTheUncheckedFindingsAlong_AndBlocksANewSuggestion()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_unlink");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            Assert.True(await new EfContractStore(db).UnlinkDocumentAsync(setup.Contract.Id, setup.DocumentId, Ct));
        }

        Assert.Equal((0, 0, 0, 0, false, true), await setup.CountsAsync(data));
        await using var check = data.Context();
        var claim = (await data.Queue(check).ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await data.Queue(check).ReadContractContextAsync(claim, Ct))!;
        Assert.True(context.LinkBlocked);
    }

    [Fact]
    public async Task Unlink_KeepsWhatAPersonChecked_AndAHiddenAlertsDeadline()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_unlink_checked");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE tariffs SET needs_review = false", Ct);
            await db.Database.ExecuteSqlAsync($"UPDATE contract_price_alerts SET dismissed_at = {Start}", Ct);
        }

        await using (var db = data.Context())
        {
            Assert.True(await new EfContractStore(db).UnlinkDocumentAsync(setup.Contract.Id, setup.DocumentId, Ct));
            Assert.False(await new EfContractStore(db).UnlinkDocumentAsync(setup.Contract.Id, setup.DocumentId, Ct));
        }

        Assert.Equal((1, 0, 1, 1, false, true), await setup.CountsAsync(data));
    }

    [Fact]
    public async Task APersonLinkingTheDocumentAgain_LiftsTheBlock()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_relink");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            await new EfContractStore(db).UnlinkDocumentAsync(setup.Contract.Id, setup.DocumentId, Ct);
        }

        await using (var db = data.Context())
        {
            var linked = await new EfContractStore(db).LinkDocumentAsync(setup.Contract.Id, setup.DocumentId, QueueDatabase.Owner, Start, Ct);
            Assert.Equal(DocumentLinkResult.Linked, linked);
        }

        Assert.Equal((true, false), ((await setup.CountsAsync(data)).Linked, (await setup.CountsAsync(data)).Blocked));
    }

    [Fact]
    public async Task Discard_RemovesTheAutomaticCancellation_AndBlocksItsDocuments()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_discard");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            var store = new EfContractStore(db);
            var contract = (await store.FindAsync(setup.Contract.Id, QueueDatabase.Owner, Ct))!;
            await store.RemoveAsync(contract, Ct);
            await store.SaveAsync(Ct);
        }

        // The contract's values go with it by cascade; the deadline needs the explicit step, and the block keeps the document from coming back.
        Assert.Equal((0, 0, 0, 0, false, true), await setup.CountsAsync(data));
    }

    [Fact]
    public async Task Release_DropsTheLinkAndTheUncheckedFindings_ButMakesNoBlock()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_release");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            var store = new EfContractStore(db);
            Assert.True(await store.ReleaseDocumentAsync(setup.DocumentId, Ct));
            await store.SaveAsync(Ct);
        }

        Assert.Equal((0, 0, 0, 0, false, false), await setup.CountsAsync(data));
        await using var again = data.Context();
        Assert.False(await new EfContractStore(again).ReleaseDocumentAsync(setup.DocumentId, Ct));
    }

    [Fact]
    public async Task ADocumentOnAnotherAccountsPrivateContract_IsAnswerdLikeNoDocument_ButOnAVisibleContractAsLinkedElsewhere()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_link_hidden");
        var setup = await ContractFindingsSetup.CreateAsync(data, isPrivate: true);
        var other = Guid.CreateVersion7();
        var mine = await AddContractAsync(data, other, isPrivate: false);
        await using (var db = data.Context())
        {
            // The document is shared, so the other account sees it; its link points to a private contract of the owner.
            await db.Database.ExecuteSqlAsync($"UPDATE documents SET is_private = false WHERE id = {setup.DocumentId}", Ct);
            var hidden = await new EfContractStore(db).LinkDocumentAsync(mine.Id, setup.DocumentId, other, Start, Ct);
            Assert.Equal(DocumentLinkResult.DocumentNotFound, hidden);
            await db.Database.ExecuteSqlAsync($"UPDATE contracts SET is_private = false WHERE id = {setup.Contract.Id}", Ct);
        }

        await using var visible = data.Context();
        Assert.Equal(DocumentLinkResult.LinkedElsewhere, await new EfContractStore(visible).LinkDocumentAsync(mine.Id, setup.DocumentId, other, Start, Ct));
    }

    [Fact]
    public async Task ATariffAndAReading_AreFoundOnlyOnTheirContract_AndDismissingHidesTheAlert()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_find_dismiss");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        var another = await AddContractAsync(data, QueueDatabase.Owner, isPrivate: false);
        await using var db = data.Context();
        var store = new EfContractStore(db);
        var tariff = await db.Tariffs.AsNoTracking().SingleAsync(Ct);
        var reading = await db.Readings.AsNoTracking().SingleAsync(Ct);

        Assert.NotNull(await store.FindTariffAsync(setup.Contract.Id, tariff.Id, Ct));
        Assert.Null(await store.FindTariffAsync(another.Id, tariff.Id, Ct));
        Assert.NotNull(await store.FindReadingAsync(setup.Contract.Id, reading.Id, Ct));
        Assert.Null(await store.FindReadingAsync(another.Id, reading.Id, Ct));

        Assert.False(await store.DismissPriceAlertAsync(another.Id, setup.AlertId, Start, Ct));
        Assert.NotNull(await store.OpenPriceAlertAsync(setup.Contract.Id, Ct));
        Assert.True(await store.DismissPriceAlertAsync(setup.Contract.Id, setup.AlertId, Start, Ct));
        Assert.True(await store.DismissPriceAlertAsync(setup.Contract.Id, setup.AlertId, Start, Ct));
        Assert.Null(await store.OpenPriceAlertAsync(setup.Contract.Id, Ct));
        Assert.Equal(1, (await setup.CountsAsync(data)).Deadlines);
    }

    [Fact]
    public async Task TheJobAfterAnUnlink_PlansNothingForTheBlockedDocument()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "store_blocked_stage");
        var setup = await ContractFindingsSetup.CreateAsync(data);
        await using (var db = data.Context())
        {
            await new EfContractStore(db).UnlinkDocumentAsync(setup.Contract.Id, setup.DocumentId, Ct);
        }

        await using var check = data.Context();
        var queue = data.Queue(check);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        var context = (await queue.ReadContractContextAsync(claim, Ct))!;
        var match = ContractMatcher.Match(Bill.Expected, context);

        Assert.Equal(("blocked", false), (match.By, match.Found));
        Assert.Equal(JobStage.Contracts, (await data.JobAsync(setup.DocumentId))!.Stage);
    }
}
