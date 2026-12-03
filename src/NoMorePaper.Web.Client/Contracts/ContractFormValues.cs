using System.Globalization;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Classification;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>
/// What the contract form holds while it is edited, and the check that turns it into a request. Numbers are text, as
/// typed, so a wrong one can be said at its field. Pure logic; the limits are those of the domain
/// (<c>UtilityContract</c>, <c>ContractTerm</c>, <c>NoticePeriod</c>).
/// </summary>
public sealed class ContractFormValues
{
    private const int MaxProvider = 100;
    private const int MaxNumber = 64;
    private const int MaxMonths = 120;
    private const int PrepaymentDecimals = 2;
    private const int TargetDecimals = 6;
    private const string Currency = "EUR";

    public CommodityDto Commodity { get; set; } = CommodityDto.Electricity;

    public string Provider { get; set; } = string.Empty;

    public string ContractNumber { get; set; } = string.Empty;

    public bool IsPrivate { get; set; }

    public DateOnly? Start { get; set; }

    public string InitialMonths { get; set; } = string.Empty;

    public string RenewalMonths { get; set; } = string.Empty;

    public string NoticeValue { get; set; } = string.Empty;

    public NoticeUnitDto NoticeUnit { get; set; } = NoticeUnitDto.Weeks;

    public string Prepayment { get; set; } = string.Empty;

    public string TargetPrice { get; set; } = string.Empty;

    /// <summary>The values of a contract as they are shown in the form.</summary>
    public static ContractFormValues From(ContractDto contract, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(culture);
        return new ContractFormValues
        {
            Commodity = contract.Commodity,
            Provider = contract.Provider,
            ContractNumber = contract.ContractNumber ?? string.Empty,
            IsPrivate = contract.IsPrivate,
            Start = contract.Term?.Start,
            InitialMonths = contract.Term?.InitialMonths.ToString(culture) ?? string.Empty,
            RenewalMonths = contract.Term?.RenewalMonths.ToString(culture) ?? string.Empty,
            NoticeValue = contract.Notice?.Value.ToString(culture) ?? string.Empty,
            NoticeUnit = contract.Notice?.Unit ?? NoticeUnitDto.Weeks,
            Prepayment = contract.MonthlyPrepayment is { } money ? FieldFormat.AmountInput(money.Value, culture) : string.Empty,
            TargetPrice = contract.TargetPrice is { } target ? target.ToString("0.00####", culture) : string.Empty,
        };
    }

    /// <summary>The request, or the field that is wrong or missing (a key of <see cref="ContractFormField"/>).</summary>
    public ContractFormCheck Check(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var provider = Provider.Trim();
        if (provider.Length is 0 or > MaxProvider)
        {
            return ContractFormCheck.Wrong(ContractFormField.Provider);
        }

        var number = string.IsNullOrWhiteSpace(ContractNumber) ? null : ContractNumber.Trim();
        if (number is { Length: > MaxNumber })
        {
            return ContractFormCheck.Wrong(ContractFormField.Number);
        }

        if (!TryMonths(InitialMonths, culture, out var initial))
        {
            return ContractFormCheck.Wrong(ContractFormField.Initial);
        }

        if (!TryMonths(RenewalMonths, culture, out var renewal))
        {
            return ContractFormCheck.Wrong(ContractFormField.Renewal);
        }

        // Months without a start say nothing: the term counts from the start.
        if (Start is null && (initial is not null || renewal is not null))
        {
            return ContractFormCheck.Wrong(ContractFormField.Start);
        }

        if (!TryNotice(culture, out var notice))
        {
            return ContractFormCheck.Wrong(ContractFormField.Notice);
        }

        if (!TryAmount(Prepayment, culture, PrepaymentDecimals, out var prepayment))
        {
            return ContractFormCheck.Wrong(ContractFormField.Prepayment);
        }

        if (!TryAmount(TargetPrice, culture, TargetDecimals, out var target))
        {
            return ContractFormCheck.Wrong(ContractFormField.Target);
        }

        ContractTermDto? term = Start is { } start ? new ContractTermDto(start, initial ?? 0, renewal ?? 0) : null;
        MoneyDto? money = prepayment is { } value ? new MoneyDto(value, Currency) : null;
        return ContractFormCheck.Right(new ContractSaveDto(Commodity, provider, number, IsPrivate, term, notice, money, target));
    }

    private static bool TryMonths(string text, CultureInfo culture, out int? months)
    {
        months = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!int.TryParse(text.Trim(), NumberStyles.None, culture, out var value) || value > MaxMonths)
        {
            return false;
        }

        months = value;
        return true;
    }

    private bool TryNotice(CultureInfo culture, out NoticePeriodDto? notice)
    {
        notice = null;
        if (string.IsNullOrWhiteSpace(NoticeValue))
        {
            return true;
        }

        var max = NoticeUnit switch
        {
            NoticeUnitDto.Days => 366,
            NoticeUnitDto.Weeks => 52,
            _ => 24,
        };
        if (!int.TryParse(NoticeValue.Trim(), NumberStyles.None, culture, out var value) || value > max)
        {
            return false;
        }

        notice = new NoticePeriodDto(value, NoticeUnit);
        return true;
    }

    // An amount of at least 0; empty means none. Decimals beyond what the field allows are refused, not rounded.
    private static bool TryAmount(string text, CultureInfo culture, int decimals, out decimal? amount)
    {
        amount = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!FieldFormat.TryParseAmount(text, culture, out var value) || value < 0m || decimal.Round(value, decimals) != value)
        {
            return false;
        }

        amount = value;
        return true;
    }
}
