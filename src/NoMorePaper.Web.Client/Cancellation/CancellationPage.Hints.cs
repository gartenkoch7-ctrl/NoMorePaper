using System.Globalization;
using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.Web.Client.Cancellation;

/// <summary>Texts that tell which dates a letter kind will name.</summary>
public sealed partial class CancellationPage
{
    private string KindHint(CancellationKindDto kind) => kind switch
    {
        CancellationKindDto.Ordinary => ThisContract?.NextCancellation is { } window
            ? L["KdOrdinaryHint", Date(window.EndsOn), Date(window.LastDay)]
            : L["KdOrdinaryUnknown"],
        // The letter names the newest notice (also a hidden or old one); the contract page's alert only covers a recent, visible one.
        CancellationKindDto.PriceIncrease => (_preview?.PriceNoticeFrom ?? _detail?.PriceAlert?.EffectiveFrom) is { } since
            ? L["KdPriceHint", Date(since)]
            : L["KdPriceUnknown"],
        _ => L["KdMoveHint"],
    };

    private static string Date(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);
}
