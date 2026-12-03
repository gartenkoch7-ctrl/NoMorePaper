using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// What the contract stage writes for one document (M6), made by <see cref="ContractPlanner"/> and written by
/// <see cref="IContractRecognitionQueue.CompleteContractsAsync"/> in one transaction. The values an earlier run took
/// from the same document and nobody checked yet are replaced by these.
/// </summary>
/// <param name="OwnerId">The document's owner when the context was read; checked again under the lock.</param>
/// <param name="IsPrivate">Whether the document was private then; checked again under the lock.</param>
/// <param name="LinkedContractId">The contract it hung on then; checked again under the lock.</param>
/// <param name="NewContract">A suggested new contract ("neuer Vertrag"), with <paramref name="NewMeter"/>.</param>
/// <param name="NewMeter">The meter of <paramref name="NewContract"/>.</param>
/// <param name="ContractId">The contract the values go to; <c>null</c> when the document belongs to none.</param>
/// <param name="SuggestLink">Whether the document is put on the contract as a suggestion ("zu Vertrag X").</param>
/// <param name="Tariff">Prices read from it, "to be checked".</param>
/// <param name="MeterId">The meter the values go to.</param>
/// <param name="MeterUnit">What that meter counts in.</param>
/// <param name="MeterValues">Meter values in the meter's unit, "to be checked".</param>
/// <param name="Increase">An announced price increase.</param>
/// <param name="SpecialCancellation">The special cancellation deadline for <paramref name="Increase"/>, unless its day is past.</param>
public sealed record ContractPlan(
    Guid OwnerId,
    bool IsPrivate,
    Guid? LinkedContractId,
    UtilityContract? NewContract,
    Meter? NewMeter,
    Guid? ContractId,
    bool SuggestLink,
    Tariff? Tariff,
    Guid? MeterId,
    Unit? MeterUnit,
    IReadOnlyList<MeterValue> MeterValues,
    PriceIncrease? Increase,
    Deadline? SpecialCancellation)
{
    /// <summary>A plan that takes nothing from the document: only the unchecked values of earlier runs go.</summary>
    public static ContractPlan Nothing(ContractContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new ContractPlan(context.OwnerId, context.IsPrivate, context.LinkedContractId, null, null, null, false, null, null, null, [], null, null);
    }
}
