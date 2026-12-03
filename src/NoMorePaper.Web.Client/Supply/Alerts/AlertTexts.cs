using System.Globalization;
using Microsoft.Extensions.Localization;
using MudBlazor;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Supply.Alerts;

/// <summary>
/// The word, the symbol and the sentence of a note in the page's language. Pure logic beside the localizer: a note is
/// never told by colour or symbol alone, so every kind has a word (<see cref="Name"/>) next to its symbol.
/// </summary>
public sealed class AlertTexts(IStringLocalizer localizer, CultureInfo culture)
{
    private const decimal Hundred = 100m;

    private readonly IStringLocalizer _l = localizer ?? throw new ArgumentNullException(nameof(localizer));
    private readonly CultureInfo _culture = culture ?? throw new ArgumentNullException(nameof(culture));

    public static string Symbol(ContractAlertKindDto kind) => kind switch
    {
        ContractAlertKindDto.PriceIncrease => Icons.Material.Outlined.TrendingUp,
        ContractAlertKindDto.HighUsage => Icons.Material.Outlined.Bolt,
        ContractAlertKindDto.PrepaymentTooHigh or ContractAlertKindDto.PrepaymentTooLow => Icons.Material.Outlined.AccountBalanceWallet,
        ContractAlertKindDto.ReadingDue => Icons.Material.Outlined.Event,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind."),
    };

    /// <summary>"Preiserhöhung", "Abschlag zu hoch", …: the word that goes with the symbol.</summary>
    public string Name(ContractAlertKindDto kind) => _l["HnKind" + kind];

    /// <summary>The whole sentence of the note, with its figures in the page's language.</summary>
    public string Sentence(ContractAlertDto alert)
    {
        ArgumentNullException.ThrowIfNull(alert);
        return alert.Kind switch
        {
            ContractAlertKindDto.PriceIncrease => PriceIncrease(alert),
            ContractAlertKindDto.HighUsage when alert is { Day: { } day, Value: { } amount, Ratio: { } ratio, Reference: { } median }
                => _l["HnHighUsage", Date(day), Number(amount), Number(ratio), Number(median)],
            ContractAlertKindDto.PrepaymentTooHigh when alert is { Value: { } prepayment, Reference: { } cost, Ratio: { } deviation }
                => _l["HnPrepaymentHigh", Money(prepayment, alert.Currency), Money(cost, alert.Currency), Percent(Math.Abs(deviation))],
            ContractAlertKindDto.PrepaymentTooLow when alert is { Value: { } prepayment, Reference: { } cost, Ratio: { } deviation }
                => _l["HnPrepaymentLow", Money(prepayment, alert.Currency), Money(cost, alert.Currency), Percent(Math.Abs(deviation))],
            ContractAlertKindDto.ReadingDue when alert.Day is { } due => _l["HnReadingDue", Date(due)],
            _ => Name(alert.Kind),
        };
    }

    private string PriceIncrease(ContractAlertDto alert)
    {
        if (alert is { Day: { } from, Value: { } now, Reference: { } before, Ratio: { } change })
        {
            return _l["HnPriceIncreasePrices", Date(from), Money(before, alert.Currency), Money(now, alert.Currency), Percent(change)];
        }

        return alert.Day is { } day ? _l["HnPriceIncrease", Date(day)] : Name(alert.Kind);
    }

    private string Date(DateOnly day) => day.ToString("d", _culture);

    private string Number(decimal value) => value.ToString("0.##", _culture);

    private string Percent(decimal fraction) => (fraction * Hundred).ToString("0.#", _culture) + " %";

    // A price per unit has more places than a sum; "0.00##" keeps two and shows up to four.
    private string Money(decimal value, string? currency) =>
        $"{value.ToString("#,##0.00##", _culture)} {currency}".TrimEnd();
}
