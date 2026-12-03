using NoMorePaper.Application.Supply.History;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Server.Accounts;

namespace NoMorePaper.Server.Supply.History;

/// <summary>
/// The history of a contract behind the cookie (M6 track D): <c>GET /api/history/contracts/{id}?range=&amp;view=</c>.
/// <c>range</c> is <c>TwelveMonths</c>, <c>ThreeYears</c> (default) or <c>All</c>; <c>view</c> is <c>WorkingPrice</c>
/// (default), <c>EffectivePrice</c> or <c>Consumption</c>, both by name, any case. Another value is a validation problem
/// on its field; an unknown or invisible contract is 404 (ADR-0023).
/// </summary>
internal static class HistoryEndpoints
{
    public static RouteGroupBuilder MapHistoryEndpoints(this RouteGroupBuilder api)
    {
        api.MapGroup("/history").MapGet("/contracts/{contractId:guid}", GetAsync);
        return api;
    }

    private static async Task<IResult> GetAsync(
        Guid contractId, string? range, string? view, GetContractHistory get, ILogger<GetContractHistory> logger, CancellationToken cancellationToken)
    {
        if (!TryName(range, HistoryRangeDto.ThreeYears, out var chosenRange))
        {
            logger.HistoryRefused(nameof(range));
            return Refused(nameof(range));
        }

        if (!TryName(view, HistoryViewDto.WorkingPrice, out var chosenView))
        {
            logger.HistoryRefused(nameof(view));
            return Refused(nameof(view));
        }

        var history = await get.GetAsync(contractId, (HistoryRange)chosenRange, (HistoryView)chosenView, cancellationToken).ConfigureAwait(false);
        logger.HistoryAnswered(contractId, history is not null);
        return history is null ? AccountResponses.NotFound() : TypedResults.Ok(history.ToDto());
    }

    // By name only: Enum.TryParse would also take "7" or "1,2".
    private static bool TryName<T>(string? text, T fallback, out T value)
        where T : struct, Enum
    {
        if (string.IsNullOrEmpty(text))
        {
            value = fallback;
            return true;
        }

        var name = Enum.GetNames<T>().FirstOrDefault(candidate => string.Equals(candidate, text, StringComparison.OrdinalIgnoreCase));
        value = name is null ? fallback : Enum.Parse<T>(name);
        return name is not null;
    }

    private static IResult Refused(string field) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = ["invalid"] });
}
