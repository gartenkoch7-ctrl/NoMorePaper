using System.Globalization;
using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>The sentences of the facts list; each says "nicht bekannt" in words where a value is missing.</summary>
public sealed partial class ContractDetail
{
    private string TermText(ContractDto contract) => contract.Term is { } term
        ? L["CtTermText", Date(term.Start), L[ContractLabels.MonthsKey(term.InitialMonths), term.InitialMonths], L[ContractLabels.MonthsKey(term.RenewalMonths), term.RenewalMonths]]
        : L["CtUnknown"];

    private string NoticeText(ContractDto contract) => contract.Notice is { } notice
        ? L[ContractLabels.NoticeKey(notice), notice.Value]
        : L["CtUnknown"];

    private string PrepaymentText(ContractDto contract) => contract.MonthlyPrepayment is { } prepayment
        ? L["CtPerMonth", ContractLabels.Amount(prepayment.Value, prepayment.Currency, CultureInfo.CurrentCulture)]
        : L["CtUnknown"];

    private string TargetText(ContractDto contract) => contract.TargetPrice is { } target
        ? $"{target.ToString("0.00####", CultureInfo.CurrentCulture)} €"
            + (contract.Meter is { } meter ? $"/{ContractLabels.UnitSymbol(meter.Unit)}" : string.Empty)
        : L["CtUnknown"];

    private string CancellationText(ContractDto contract) => contract.NextCancellation is { } window
        ? L["CtCancellationWindow", Date(window.LastDay), Date(window.EndsOn)]
        : L["CtUnknown"];
}
