namespace NoMorePaper.Contracts.Supply;

/// <summary>The prices of a contract from a day on; working and base price kept apart.</summary>
/// <param name="ValidTo">Last day; <c>null</c> while open-ended.</param>
/// <param name="Unit">Unit of the working price.</param>
/// <param name="Currency">ISO 4217 code of both prices.</param>
/// <param name="VatRate">VAT as a fraction, e.g. 0.19; set for net prices.</param>
/// <param name="BonusNote">Bonuses as noted on the bill; never part of a price.</param>
/// <param name="NeedsReview">Read from a document and not confirmed yet ("to be checked").</param>
public sealed record TariffDto(
    Guid Id,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    UnitDto Unit,
    PriceComponentDto WorkingPrice,
    PriceComponentDto BasePrice,
    string Currency,
    bool IncludesVat,
    decimal? VatRate,
    string? BonusNote,
    bool NeedsReview,
    Guid? DocumentId);
