using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>The page of one contract.</summary>
/// <param name="CurrentTariff">The prices valid today; <c>null</c> when none is known for today.</param>
/// <param name="Documents">Documents on the contract the account may see, the newest link first.</param>
/// <param name="Years">Consumption and cost per year, oldest first.</param>
/// <param name="PriceAlert">The newest price increase that is not dismissed; <c>null</c> without one.</param>
/// <param name="CancellationDeadlineId">The open deadline "Kündigung" for the next cancellation date; <c>null</c> while there is none.</param>
public sealed record ContractDetailDto(
    ContractDto Contract,
    TariffDto? CurrentTariff,
    IReadOnlyList<ContractDocumentDto> Documents,
    IReadOnlyList<ContractYearDto> Years,
    PriceAlertDto? PriceAlert,
    Guid? CancellationDeadlineId);
