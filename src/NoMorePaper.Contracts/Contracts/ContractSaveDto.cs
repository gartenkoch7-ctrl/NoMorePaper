using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>Creates a contract by hand or changes one; the commodity cannot change once it exists.</summary>
/// <param name="Provider">1 to 100 characters.</param>
/// <param name="ContractNumber">At most 64 characters; <c>null</c> or blank for none.</param>
/// <param name="IsPrivate">Only the owner sees it.</param>
/// <param name="Term">Running time; <c>null</c> while not known.</param>
/// <param name="Notice">Notice period; <c>null</c> while not known.</param>
/// <param name="MonthlyPrepayment">The monthly prepayment, not negative; <c>null</c> while not known.</param>
/// <param name="TargetPrice">Target gross price per unit, at most six decimal places; <c>null</c> for none.</param>
public sealed record ContractSaveDto(
    CommodityDto Commodity,
    string Provider,
    string? ContractNumber,
    bool IsPrivate,
    ContractTermDto? Term,
    NoticePeriodDto? Notice,
    MoneyDto? MonthlyPrepayment,
    decimal? TargetPrice);
