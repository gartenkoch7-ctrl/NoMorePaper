using System.Globalization;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Classification;

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// The one-line description of a deadline on the page, e.g. "Zahlung: Stadtwerke, 84,20 €": the kind, then
/// correspondent, what is to be done, the time of an appointment and the amount, each only when known. The
/// amount is shown only in the app; calendar titles never carry it (ADR-0028). Pure logic.
/// </summary>
public static class DeadlineSentence
{
    /// <summary>The resource key of the kind's name ("DlKindPayment" → "Zahlung").</summary>
    public static string KindKey(DeadlineKindDto kind) => "DlKind" + kind;

    /// <param name="kindName">The kind's name in the UI language (<see cref="KindKey"/>).</param>
    public static string For(DeadlineDto deadline, string kindName, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(deadline);
        ArgumentNullException.ThrowIfNull(culture);
        List<string> parts = [];
        Add(parts, deadline.Correspondent);
        Add(parts, deadline.What);
        if (deadline is { Kind: DeadlineKindDto.Appointment, DueTime: { } time })
        {
            parts.Add(time.ToString("t", culture));
        }

        if (deadline.Amount is { } amount)
        {
            parts.Add(Amount(amount, culture));
        }

        return parts.Count == 0 ? kindName : $"{kindName}: {string.Join(", ", parts)}";
    }

    /// <summary>Euro with its sign as in the design ("84,20 €"); other currencies by their code, as elsewhere in the app.</summary>
    public static string Amount(MoneyDto money, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(money);
        return string.Equals(money.Currency, "EUR", StringComparison.OrdinalIgnoreCase)
            ? $"{money.Value.ToString("N2", culture)} €"
            : FieldFormat.Amount(money, culture);
    }

    private static void Add(List<string> parts, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            parts.Add(text.Trim());
        }
    }
}
