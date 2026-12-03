using Microsoft.EntityFrameworkCore;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Contracts.Recognition.ContractQueueSetup;

namespace NoMorePaper.Infrastructure.Tests.Contracts;

/// <summary>
/// A document on a contract with what the recognition read from it and nobody checked yet: a tariff, a bill value, a
/// price alert and the alert's automatic special cancellation (M6 review).
/// </summary>
internal sealed record ContractFindingsSetup(Guid DocumentId, UtilityContract Contract, Guid DeadlineId, Guid AlertId)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<ContractFindingsSetup> CreateAsync(QueueDatabase data, bool isPrivate = false, bool linked = true)
    {
        var documentId = await ContractJobAsync(data, isPrivate);
        var contract = await AddContractAsync(data, QueueDatabase.Owner, isPrivate);
        var day = new DateOnly(2026, 11, 1);
        var deadline = Deadline.Recognize(documentId, DeadlineKind.Cancellation, day.AddMonths(2), null, "Sonderkündigung wegen Preiserhöhung", null, Start);
        var alertId = Guid.CreateVersion7();
        await using var db = data.Context();
        var meter = await db.Meters.SingleAsync(candidate => candidate.ContractId == contract.Id, Ct);
        var prices = new TariffPrices(new PriceComponent(0.30m, PriceBasis.PerUnit), new PriceComponent(12m, PriceBasis.PerMonth), "EUR", true, 0.19m);
        db.Tariffs.Add(Tariff.Create(contract.Id, Commodity.Electricity, day, null, Unit.KilowattHour, prices, null, documentId, Start));
        db.Readings.Add(Reading.Record(meter.Id, day, 100m, ReadingSource.Invoice, documentId, Start));
        db.Deadlines.Add(deadline);
        await db.SaveChangesAsync(Ct);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO contract_price_alerts (id, contract_id, document_id, effective_from, currency, deadline_id, created_at) VALUES ({alertId}, {contract.Id}, {documentId}, {day}, 'EUR', {deadline.Id}, {Start})",
            Ct);
        if (linked)
        {
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO contract_documents (document_id, contract_id, suggested, linked_at) VALUES ({documentId}, {contract.Id}, true, {Start})", Ct);
        }

        return new ContractFindingsSetup(documentId, contract, deadline.Id, alertId);
    }

    /// <returns>The numbers of tariffs, bill values, alerts and deadlines, and whether the document has a link and a block.</returns>
    public async Task<(int Tariffs, int Readings, int Alerts, int Deadlines, bool Linked, bool Blocked)> CountsAsync(QueueDatabase data)
    {
        await using var db = data.Context();
        return (
            await db.Tariffs.CountAsync(Ct),
            await db.Readings.CountAsync(Ct),
            await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM contract_price_alerts").SingleAsync(Ct),
            await db.Deadlines.CountAsync(Ct),
            await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM contract_documents WHERE document_id = {DocumentId}").SingleAsync(Ct) > 0,
            await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM contract_link_blocks WHERE document_id = {DocumentId}").SingleAsync(Ct) > 0);
    }
}
