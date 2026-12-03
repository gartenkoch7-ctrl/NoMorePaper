using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts;

/// <summary>An announced price increase of a contract with old and new prices (ADR-0029); the hint stays until it is dismissed.</summary>
/// <param name="BaseBasis">Basis of both base prices; <c>null</c> without base prices.</param>
/// <param name="DeadlineId">The special cancellation deadline; <c>null</c> while there is none.</param>
/// <param name="DocumentId">The price letter; <c>null</c> once it is deleted for good.</param>
public sealed record PriceAlertView(
    Guid Id,
    Guid ContractId,
    DateOnly EffectiveFrom,
    decimal? OldWorkingPrice,
    decimal? NewWorkingPrice,
    decimal? OldBasePrice,
    decimal? NewBasePrice,
    PriceBasis? BaseBasis,
    string Currency,
    Guid? DeadlineId,
    Guid? DocumentId)
{
    /// <summary>The hint is still shown this many days after the new prices apply; nobody has to dismiss it to make it go away.</summary>
    public const int ShownDaysAfterEffective = 90;

    /// <summary>Whether the hint is still to be shown on <paramref name="today"/>.</summary>
    public bool IsCurrent(DateOnly today) => today <= EffectiveFrom.AddDays(ShownDaysAfterEffective);
}
