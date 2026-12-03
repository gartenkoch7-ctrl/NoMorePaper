using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Processing;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>Documents, contracts and plans for the queue tests of the contract stage (M6).</summary>
internal static class ContractQueueSetup
{
    public static readonly DateTimeOffset Start = QueueDatabase.Start;

    public static InvoiceSample Bill => InvoiceSamples.Load()[0];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // A recognized document with the bill's text whose job waits at the contract stage.
    public static async Task<Guid> ContractJobAsync(QueueDatabase data, bool isPrivate)
    {
        var id = await data.AddRecognitionJobAsync(Start, isPrivate: isPrivate);
        await using var db = data.Context();
        var contracts = nameof(JobStage.Contracts);
        await db.Database.ExecuteSqlAsync($"UPDATE documents SET content_text = {Bill.Text} WHERE id = {id}", Ct);
        await db.Database.ExecuteSqlAsync($"UPDATE processing_jobs SET stage = {contracts} WHERE document_id = {id}", Ct);
        return id;
    }

    public static async Task<UtilityContract> AddContractAsync(QueueDatabase data, Guid owner, bool isPrivate)
    {
        await using var db = data.Context();
        var contract = UtilityContract.Create(owner, isPrivate, Commodity.Electricity, "Stadtwerke Musterstadt", "VK-7741-2209", Start);
        db.Contracts.Add(contract);
        db.Meters.Add(Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, Start));
        await db.SaveChangesAsync(Ct);
        return contract;
    }

    public static ContractPlan Plan(ContractReading reading, ContractContext context, ContractMatch match, Guid id) =>
        ContractPlanner.Plan(reading, context, match, id, DateOnly.FromDateTime(Start.UtcDateTime), Start);
}
