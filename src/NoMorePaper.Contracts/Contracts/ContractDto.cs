using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>A utility contract as the signed-in account sees it.</summary>
/// <param name="ContractNumber">The provider's contract number; <c>null</c> while not known.</param>
/// <param name="IsPrivate">Only the owner sees it.</param>
/// <param name="CanEdit">The account may change, confirm or end it.</param>
/// <param name="Term">Running time; <c>null</c> while not known.</param>
/// <param name="Notice">Notice period; <c>null</c> while not known.</param>
/// <param name="MonthlyPrepayment">The monthly prepayment (Abschlag); <c>null</c> while not known.</param>
/// <param name="TargetPrice">The user's target gross price per unit; <c>null</c> when none is set.</param>
/// <param name="EndedOn">Last day once it ended; <c>null</c> while it runs.</param>
/// <param name="NextCancellation">The next chance to cancel; <c>null</c> without one (unknown term or notice, runs on, not active).</param>
/// <param name="Meter">Its meter; <c>null</c> while it has none.</param>
public sealed record ContractDto(
    Guid Id,
    CommodityDto Commodity,
    string Provider,
    string? ContractNumber,
    ContractStateDto State,
    bool IsPrivate,
    bool CanEdit,
    ContractTermDto? Term,
    NoticePeriodDto? Notice,
    MoneyDto? MonthlyPrepayment,
    decimal? TargetPrice,
    DateOnly? EndedOn,
    CancellationWindowDto? NextCancellation,
    MeterDto? Meter);
