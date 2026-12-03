using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>
/// An announced price increase of a contract (ADR-0029) with old and new prices; offers the cancellation letter and
/// the price comparison, does nothing by itself.
/// </summary>
/// <param name="EffectiveFrom">First day of the new prices.</param>
/// <param name="OldWorkingPrice">Working price per unit before; <c>null</c> when the letter does not say.</param>
/// <param name="BaseBasis">Basis of both base prices; <c>null</c> without base prices.</param>
/// <param name="Currency">ISO 4217 code of all prices.</param>
/// <param name="DeadlineId">The special cancellation deadline; <c>null</c> while there is none.</param>
/// <param name="DocumentId">The price letter; <c>null</c> once it is deleted for good.</param>
public sealed record PriceAlertDto(
    Guid Id,
    Guid ContractId,
    DateOnly EffectiveFrom,
    decimal? OldWorkingPrice,
    decimal? NewWorkingPrice,
    decimal? OldBasePrice,
    decimal? NewBasePrice,
    PriceBasisDto? BaseBasis,
    string Currency,
    Guid? DeadlineId,
    Guid? DocumentId);
