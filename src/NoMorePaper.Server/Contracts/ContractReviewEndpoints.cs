using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Server.Accounts;
using NoMorePaper.Server.Classification;

namespace NoMorePaper.Server.Contracts;

/// <summary>
/// What the owner of a contract checks or hides (ADR-0029): <c>POST /api/contracts/{id}/tariffs/{tariffId}/confirm</c>,
/// <c>POST .../readings/{readingId}/confirm</c> and <c>POST .../price-alerts/{alertId}/dismiss</c>, each 204. A contract
/// the account may not see, or a value that is not the contract's, answers 404 (ADR-0023), one it sees but does not own 403.
/// </summary>
internal static class ContractReviewEndpoints
{
    public static RouteGroupBuilder MapContractReviewEndpoints(this RouteGroupBuilder contract)
    {
        contract.MapPost("/tariffs/{tariffId:guid}/confirm", (Guid id, Guid tariffId, ReviewContractValues review, AccountSessions sessions, HttpContext context, ILogger<ReviewContractValues> logger, CancellationToken cancellationToken) =>
            AnswerAsync("confirm-tariff", id, review.ConfirmTariffAsync(id, tariffId, cancellationToken), sessions, context, logger));
        contract.MapPost("/readings/{readingId:guid}/confirm", (Guid id, Guid readingId, ReviewContractValues review, AccountSessions sessions, HttpContext context, ILogger<ReviewContractValues> logger, CancellationToken cancellationToken) =>
            AnswerAsync("confirm-reading", id, review.ConfirmReadingAsync(id, readingId, cancellationToken), sessions, context, logger));
        contract.MapPost("/price-alerts/{alertId:guid}/dismiss", (Guid id, Guid alertId, ReviewContractValues review, AccountSessions sessions, HttpContext context, ILogger<ReviewContractValues> logger, CancellationToken cancellationToken) =>
            AnswerAsync("dismiss-price-alert", id, review.DismissPriceAlertAsync(id, alertId, cancellationToken), sessions, context, logger));
        return contract;
    }

    private static async Task<IResult> AnswerAsync(
        string action, Guid id, Task<ChangeOutcome> change, AccountSessions sessions, HttpContext context, ILogger logger)
    {
        var outcome = await change.ConfigureAwait(false);
        logger.ContractAnswered(action, id, outcome);
        return await outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
    }
}
