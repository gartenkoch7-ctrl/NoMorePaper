using System.Globalization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Application.Documents;
using NoMorePaper.Application.Telemetry;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// The owner of a contract prepares a cancellation letter (ADR-0029, M6 track E): the text from a fixed template, shown
/// as a preview, and then made as a PDF (no LLM) that is stored as a document on the contract. NoMorePaper sends nothing;
/// the user posts the letter. A letter with a missing mandatory value (the sender's name or address) is never made. The
/// document is private exactly when the contract is (ADR-0023), so it shows to the same people as the contract.
/// </summary>
public sealed class CancellationLetters(
    IContractStore contracts,
    IContractGuard guard,
    IPdfComposer pdf,
    IntakeDocument intake,
    ICurrentAccount current,
    TimeProvider time,
    ILogger<CancellationLetters> logger)
{
    private const string PdfType = "application/pdf";

    private static readonly System.Diagnostics.Metrics.Counter<long> s_letters = ApplicationTelemetry.Meter.CreateCounter<long>(
        "nomorepaper.cancellation.letters", description: "Cancellation letters made as PDF, by kind");

    /// <summary>Composes the letter for the dialog's preview; stores nothing.</summary>
    public async Task<CancellationAnswer> PreviewAsync(Guid contractId, CancellationKind kind, SenderProfile sender, CancellationToken cancellationToken)
    {
        var (letter, refusal) = await ComposeAsync("preview-letter", contractId, kind, sender, cancellationToken).ConfigureAwait(false);
        if (letter is null)
        {
            return refusal!;
        }

        logger.LetterPreviewed(current.Id, contractId, kind, letter.Missing.Count);
        return new CancellationAnswer(ChangeOutcome.Changed, letter, null);
    }

    /// <summary>Makes the PDF of the letter and puts it as a document on the contract.</summary>
    public async Task<CancellationAnswer> CreateAsync(Guid contractId, CancellationKind kind, SenderProfile sender, CancellationToken cancellationToken)
    {
        var (letter, refusal) = await ComposeAsync("create-letter", contractId, kind, sender, cancellationToken).ConfigureAwait(false);
        if (letter is null)
        {
            return refusal!;
        }

        if (!letter.IsComplete)
        {
            logger.LetterBlocked(current.Id, contractId, kind, letter.Missing.Count);
            return new CancellationAnswer(ChangeOutcome.Invalid, letter, null);
        }

        // Deleted between the guard and here: a plain 404 instead of a null dereference.
        if (await contracts.FindAsync(contractId, current.Id, cancellationToken).ConfigureAwait(false) is not { } contract)
        {
            return new CancellationAnswer(ChangeOutcome.NotFound, letter, null);
        }

        using var file = new MemoryStream();
        await pdf.ComposeTextAsync(new TextPage(letter.Heading, [], letter.Body), file, cancellationToken).ConfigureAwait(false);
        file.Position = 0;
        var today = DeadlineClock.Today(time.GetUtcNow());
        var request = new IntakeRequest(current.Id, DocumentSource.Upload, FileName(contract.Provider, today), PdfType, file);
        var taken = await intake.AcceptAsync(request, contract.IsPrivate, DuplicateScope.Owned, cancellationToken).ConfigureAwait(false);
        if (taken.DocumentId is not { } documentId)
        {
            logger.LetterNotStored(current.Id, contractId, taken.Status.ToString());
            return new CancellationAnswer(taken.Status == IntakeStatus.OwnerGone ? ChangeOutcome.AccountGone : ChangeOutcome.Conflict, letter, null);
        }

        var link = await contracts.LinkDocumentAsync(contractId, documentId, current.Id, time.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (link is DocumentLinkResult.LinkedElsewhere or DocumentLinkResult.DocumentNotFound)
        {
            logger.LetterNotStored(current.Id, contractId, link.ToString());
            return new CancellationAnswer(link == DocumentLinkResult.DocumentNotFound ? ChangeOutcome.NotFound : ChangeOutcome.Conflict, letter, null);
        }

        s_letters.Add(1, new KeyValuePair<string, object?>("nomorepaper.cancellation.kind", kind.ToString()));
        logger.LetterCreated(current.Id, contractId, kind, documentId);
        return new CancellationAnswer(ChangeOutcome.Changed, letter, documentId);
    }

    private async Task<(CancellationLetter? Letter, CancellationAnswer? Refusal)> ComposeAsync(
        string action, Guid contractId, CancellationKind kind, SenderProfile sender, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(kind) || !sender.IsWithinLimits)
        {
            logger.ContractChangeRefused(current.Id, ChangeOutcome.Invalid, action, contractId);
            return (null, new CancellationAnswer(ChangeOutcome.Invalid, null, null));
        }

        var (contract, outcome) = await guard.LoadAsync(contractId, action, cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return (null, new CancellationAnswer(outcome, null, null));
        }

        var today = DeadlineClock.Today(time.GetUtcNow());
        // Read for every kind: the page names the date beside the price-rise kind; only that letter uses it in its text.
        var alert = await contracts.LatestPriceAlertAsync(contractId, cancellationToken).ConfigureAwait(false);
        var input = new LetterInput(
            sender,
            contract.Provider,
            contract.ContractNumber,
            contract.Commodity,
            kind == CancellationKind.Ordinary ? contract.NextCancellation(today)?.EndsOn : null,
            kind == CancellationKind.PriceIncrease ? alert?.EffectiveFrom : null,
            today);
        return (CancellationLetter.Compose(kind, input) with { PriceNoticeFrom = alert?.EffectiveFrom }, null);
    }

    // The provider is the user's data, so it may hold characters a file name must not: directory separators would cut it.
    private static string FileName(string provider, DateOnly today) =>
        string.Create(CultureInfo.InvariantCulture, $"Kündigung {provider.Replace('/', ' ').Replace('\\', ' ')} {today:yyyy-MM-dd}.pdf");
}
