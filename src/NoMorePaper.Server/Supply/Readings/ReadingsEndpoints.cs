using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Server.Accounts;

namespace NoMorePaper.Server.Supply.Readings;

/// <summary>
/// The meter values of the signed-in account, behind the cookie (ADR-0029): <c>GET /api/readings/contracts/{id}</c>
/// (meter and latest values), <c>POST</c> the same address stores a value (by hand or from a confirmed photo; an odd
/// value is asked back first: 200 <c>NeedsConfirmation</c>, nothing stored), <c>GET .../photo-proposal?documentId=</c>
/// proposes a value from a meter photo. A value, a day or a photo that is refused is a validation problem on
/// <c>value</c>, <c>day</c> or <c>documentId</c>; an unknown or invisible contract is 404.
/// </summary>
internal static class ReadingsEndpoints
{
    public static RouteGroupBuilder MapReadingEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/readings");
        group.MapGet("/contracts/{contractId:guid}", ListAsync);
        group.MapPost("/contracts/{contractId:guid}", RecordAsync);
        group.MapGet("/contracts/{contractId:guid}/photo-proposal", ProposeAsync);
        group.MapHomeAssistantEndpoints();
        return api;
    }

    private static async Task<IResult> ListAsync(
        Guid contractId, GetContractReadings get, ILogger<GetContractReadings> logger, CancellationToken cancellationToken)
    {
        var readings = await get.GetAsync(contractId, cancellationToken).ConfigureAwait(false);
        logger.ReadingsListed(contractId, readings is not null);
        return readings is null ? AccountResponses.NotFound() : TypedResults.Ok(readings.ToDto());
    }

    private static async Task<IResult> RecordAsync(
        Guid contractId, ReadingCreateDto? body, RecordReading record, ICurrentAccount current, AccountSessions sessions, HttpContext context,
        ILogger<RecordReading> logger, CancellationToken cancellationToken)
    {
        if (body is null)
        {
            return Refused("value");
        }

        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            return await sessions.EndRemovedAsync(context).ConfigureAwait(false);
        }

        var entry = new ReadingEntry(
            body.Day, body.Value, body.FromPhoto ? ReadingSource.Photo : ReadingSource.Manual, body.FromPhoto ? body.DocumentId : null, body.ConfirmedUnusual);
        var result = await record.ForContractAsync(contractId, new ReaderScope(current.Id, IncludePrivate: true), entry, cancellationToken).ConfigureAwait(false);
        logger.ReadingAnswered(contractId, result.Outcome);
        return result.Outcome switch
        {
            RecordOutcome.MeterNotFound => AccountResponses.NotFound(),
            RecordOutcome.InvalidValue => Refused("value"),
            RecordOutcome.InvalidDay => Refused("day"),
            RecordOutcome.DocumentNotFound => Refused("documentId"),
            _ => TypedResults.Ok(result.ToSaveResult()),
        };
    }

    private static async Task<IResult> ProposeAsync(
        Guid contractId, Guid documentId, ProposeReadingFromPhoto propose, ILogger<ProposeReadingFromPhoto> logger, CancellationToken cancellationToken)
    {
        var proposal = await propose.ProposeAsync(contractId, documentId, cancellationToken).ConfigureAwait(false);
        logger.PhotoProposalAnswered(contractId, proposal.Status);
        return proposal.Status == PhotoProposalStatus.Unknown ? AccountResponses.NotFound() : TypedResults.Ok(proposal.ToDto());
    }

    private static IResult Refused(string field) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = ["invalid"] });
}
