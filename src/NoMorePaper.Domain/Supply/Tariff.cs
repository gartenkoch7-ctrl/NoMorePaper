namespace NoMorePaper.Domain.Supply;

/// <summary>
/// The prices of a utility contract from a day on (ADR-0029): working price per unit and base price per period,
/// kept apart (<see cref="Prices"/>). The effective gross price per unit includes the base price
/// (<see cref="TariffPrices.EffectivePricePerUnit"/>). Bonuses are only noted. A tariff read from a bill or a price
/// letter counts at once but stays <see cref="NeedsReview"/> until somebody confirms it.
/// </summary>
public sealed class Tariff
{
    /// <summary>Longest bonus note kept, e.g. "Neukundenbonus 120 € im ersten Jahr".</summary>
    public const int MaxBonusNoteLength = 200;

    // For EF Core; every other path goes through Create.
    private Tariff()
    {
    }

    /// <summary>Version 7 GUID.</summary>
    public Guid Id { get; private set; }

    public Guid ContractId { get; private set; }

    /// <summary>First day the prices apply.</summary>
    public DateOnly ValidFrom { get; private set; }

    /// <summary>Last day the prices apply; <c>null</c> while open-ended.</summary>
    public DateOnly? ValidTo { get; private set; }

    /// <summary>The unit of the working price, e.g. kWh for gas even when the meter counts m³.</summary>
    public Unit Unit { get; private set; }

    /// <summary>Price per unit, see <see cref="Prices"/>.</summary>
    public PriceComponent WorkingPrice { get; private set; } = null!;

    /// <summary>Price per day, month or year, see <see cref="Prices"/>.</summary>
    public PriceComponent BasePrice { get; private set; } = null!;

    /// <summary>ISO 4217 code of both prices, e.g. <c>EUR</c>.</summary>
    public string Currency { get; private set; } = "";

    /// <summary>Whether both prices include VAT.</summary>
    public bool IncludesVat { get; private set; }

    /// <summary>VAT as a fraction, e.g. 0.19; always set for net prices.</summary>
    public decimal? VatRate { get; private set; }

    /// <summary>Bonuses and discounts as noted on the bill; never part of a price.</summary>
    public string? BonusNote { get; private set; }

    /// <summary>Read from a document and not confirmed yet; shown as "to be checked".</summary>
    public bool NeedsReview { get; private set; }

    /// <summary>The bill or letter it was read from; <c>null</c> when entered by hand or once that document was deleted for good.</summary>
    public Guid? DocumentId { get; private set; }

    /// <summary>Last change, in UTC.</summary>
    public DateTimeOffset ChangedAt { get; private set; }

    /// <summary>The prices together, to compute costs and the effective price.</summary>
    public TariffPrices Prices => new(WorkingPrice, BasePrice, Currency, IncludesVat, VatRate);

    /// <summary>Prices of a contract; read from <paramref name="documentId"/> they need review, entered by hand they do not.</summary>
    /// <exception cref="ArgumentException">A value is invalid, or the unit does not fit the commodity.</exception>
    public static Tariff Create(
        Guid contractId, Commodity commodity, DateOnly validFrom, DateOnly? validTo, Unit unit, TariffPrices prices,
        string? bonusNote, Guid? documentId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(prices);
        if (contractId == Guid.Empty)
        {
            throw new ArgumentException("A tariff belongs to a contract.", nameof(contractId));
        }

        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("Not a document.", nameof(documentId));
        }

        CommodityUnits.Require(commodity, unit, nameof(unit));
        var tariff = new Tariff { ContractId = contractId, Unit = unit, DocumentId = documentId };
        tariff.Change(validFrom, validTo, prices, bonusNote, at);
        tariff.Id = Guid.CreateVersion7(tariff.ChangedAt);

        // Change counts as checked; a tariff read from a document is not, until somebody confirms it.
        tariff.NeedsReview = documentId is not null;
        return tariff;
    }

    /// <summary>Whether the prices apply on <paramref name="day"/>.</summary>
    public bool IsValidOn(DateOnly day) => day >= ValidFrom && (ValidTo is null || day <= ValidTo);

    /// <summary>Sets validity, prices and bonus note as an editor chose them; it then counts as checked.</summary>
    /// <exception cref="ArgumentException">A value is invalid.</exception>
    public void Change(DateOnly validFrom, DateOnly? validTo, TariffPrices prices, string? bonusNote, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(prices);
        if (validTo < validFrom)
        {
            throw new ArgumentException("The end is before the start.", nameof(validTo));
        }

        var note = string.IsNullOrWhiteSpace(bonusNote) ? null : bonusNote.Trim();
        if (note is { Length: > MaxBonusNoteLength })
        {
            throw new ArgumentException($"At most {MaxBonusNoteLength} characters.", nameof(bonusNote));
        }

        ValidFrom = validFrom;
        ValidTo = validTo;
        WorkingPrice = prices.WorkingPrice;
        BasePrice = prices.BasePrice;
        Currency = prices.Currency;
        IncludesVat = prices.IncludesVat;
        VatRate = prices.VatRate;
        BonusNote = note;
        NeedsReview = false;
        ChangedAt = at.ToUniversalTime();
    }

    /// <summary>Ends the prices on <paramref name="lastDay"/>, e.g. when new prices apply from the next day.</summary>
    /// <exception cref="ArgumentException">The day is before <see cref="ValidFrom"/>.</exception>
    public void End(DateOnly lastDay, DateTimeOffset at)
    {
        if (lastDay < ValidFrom)
        {
            throw new ArgumentException("The end is before the start.", nameof(lastDay));
        }

        ValidTo = lastDay;
        ChangedAt = at.ToUniversalTime();
    }

    /// <summary>Somebody checked the prices; they no longer need review.</summary>
    public void Confirm(DateTimeOffset at)
    {
        NeedsReview = false;
        ChangedAt = at.ToUniversalTime();
    }
}
