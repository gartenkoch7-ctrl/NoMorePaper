using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.History;

/// <summary>
/// The history of a contract (M6 track D, Stitch 22d): consumption and prices per month or year in the range, the
/// change of the selected figure per point, its text summary and the local comparison. Visibility as for the
/// contract itself (ADR-0023): a private contract of somebody else is unknown.
/// </summary>
public sealed class GetContractHistory(IContractStore contracts, ICurrentAccount current, TimeProvider time, ILogger<GetContractHistory> logger)
{
    /// <returns>The history, or <c>null</c> if the contract does not exist or the account may not see it.</returns>
    public async Task<ContractHistory?> GetAsync(Guid contractId, HistoryRange range, HistoryView view, CancellationToken cancellationToken)
    {
        var bundle = await contracts.GetAsync(contractId, current.Id, cancellationToken).ConfigureAwait(false);
        if (bundle is null)
        {
            return null;
        }

        var today = DeadlineClock.Today(time.GetUtcNow());
        var contract = bundle.Contract;
        var lastDay = contract.EndedOn is { } ended && ended < today ? ended : today;
        var source = new HistorySource(bundle);
        var (step, periods) = HistoryPeriods.For(range, source.FirstDay, lastDay);
        var figures = periods
            .Select(period => source.Figures(period, contract.EndedOn != today && IsPartial(period, step, today)))
            .Where(period => period.WorkingPrice is not null || period.Consumption is not null)
            .ToList();
        var summary = HistoryTrend.Summary(figures, view);
        var history = new ContractHistory(
            contract.Id,
            contract.Provider,
            contract.Commodity,
            source.ConsumptionUnit,
            source.PriceUnit,
            source.Currency,
            range,
            view,
            step,
            HistoryTrend.Points(figures, view),
            summary,
            Comparison(source, figures, view, contract.TargetPrice, today));
        logger.HistoryBuilt(contract.Id, range, view, step, figures.Count, summary is not null);
        return history;
    }

    // A target the meter's unit cannot be converted from is said as such, not as "no target".
    private static HistoryComparison Comparison(HistorySource source, List<PeriodFigures> figures, HistoryView view, decimal? target, DateOnly today)
    {
        var converted = source.TargetPerPriceUnit(target);
        var comparison = LocalComparison.Of(source.PricesByTariff(), figures, view, converted, today);
        return comparison with { TargetNotComparable = target is not null && converted is null };
    }

    // Only today cuts a period short; a contract's last day ends it for good.
    private static bool IsPartial(BillingPeriod period, HistoryStep step, DateOnly today)
    {
        var naturalEnd = step == HistoryStep.Year
            ? new DateOnly(period.From.Year, 12, 31)
            : period.From.AddMonths(1).AddDays(-1);
        return period.To == today && today < naturalEnd;
    }
}
