using NoMorePaper.Domain.Contracts.Costs;

namespace NoMorePaper.Application.Contracts;

/// <summary>The page of one contract.</summary>
/// <param name="Documents">The documents on it the account may see, the newest link first.</param>
/// <param name="Years">Consumption and cost per year, oldest first.</param>
/// <param name="PriceAlert">The newest price increase that is not dismissed; <c>null</c> without one.</param>
/// <param name="CancellationDeadlineId">The open deadline "Kündigung" for the next cancellation date; <c>null</c> while there is none.</param>
public sealed record ContractDetail(
    ContractView View,
    IReadOnlyList<ContractDocumentView> Documents,
    IReadOnlyList<ContractYearCost> Years,
    PriceAlertView? PriceAlert,
    Guid? CancellationDeadlineId);
