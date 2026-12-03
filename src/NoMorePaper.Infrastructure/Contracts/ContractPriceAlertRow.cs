namespace NoMorePaper.Infrastructure.Contracts;

/// <summary>
/// A row of <c>contract_price_alerts</c>: an announced price increase of a contract (ADR-0029) with old and new prices,
/// the letter it was read from and the special cancellation deadline made for it. Nothing happens without the user's
/// confirmation; the hint stays until it is dismissed. Goes with the contract.
/// </summary>
internal sealed class ContractPriceAlertRow
{
    public Guid Id { get; set; }

    public Guid ContractId { get; set; }

    /// <summary>The price letter; <c>null</c> once the document is deleted for good.</summary>
    public Guid? DocumentId { get; set; }

    /// <summary>First day of the new prices.</summary>
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>Working price per unit before; <c>null</c> when the letter does not say.</summary>
    public decimal? OldWorkingPrice { get; set; }

    public decimal? NewWorkingPrice { get; set; }

    /// <summary>Base price before, per <see cref="BaseBasis"/>; <c>null</c> when the letter does not say.</summary>
    public decimal? OldBasePrice { get; set; }

    public decimal? NewBasePrice { get; set; }

    /// <summary>Name of the <c>PriceBasis</c> of both base prices, e.g. <c>PerMonth</c>; <c>null</c> without base prices.</summary>
    public string? BaseBasis { get; set; }

    /// <summary>ISO 4217 code of all prices.</summary>
    public string Currency { get; set; } = "";

    /// <summary>The special cancellation deadline (kind "Kündigung"); <c>null</c> while none was made or after it was deleted.</summary>
    public Guid? DeadlineId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the hint was dismissed; <c>null</c> while it is shown.</summary>
    public DateTimeOffset? DismissedAt { get; set; }
}
