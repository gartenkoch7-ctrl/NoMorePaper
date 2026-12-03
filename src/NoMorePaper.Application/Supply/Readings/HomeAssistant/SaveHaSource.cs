using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>Sets up or changes the Home Assistant source of the signed-in account; the access token is stored encrypted.</summary>
public sealed class SaveHaSource(IHaSourceStore store, HaSourceSecrets secrets, ICurrentAccount current, TimeProvider clock, ILogger<SaveHaSource> logger)
{
    /// <param name="accessToken"><c>null</c> or empty keeps the stored token (the page never shows it).</param>
    public async Task<HaSaveOutcome> SaveAsync(string? address, string? accessToken, CancellationToken cancellationToken)
    {
        if (HaRules.CleanAddress(address) is not { } clean)
        {
            return Refused(HaSaveOutcome.InvalidAddress);
        }

        var given = !string.IsNullOrWhiteSpace(accessToken);
        var token = given ? HaRules.CleanToken(accessToken) : null;
        if (given && token is null)
        {
            return Refused(HaSaveOutcome.InvalidToken);
        }

        // A kept token must not follow a new address: it would reach a host the person never gave it to.
        if (!given && await store.GetAsync(current.Id, cancellationToken).ConfigureAwait(false) is { } stored
            && !HaRules.SameOrigin(stored.BaseAddress, clean))
        {
            return Refused(HaSaveOutcome.TokenRequired);
        }

        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            return Refused(HaSaveOutcome.AccountGone);
        }

        var saved = await store.SaveAsync(
            current.Id, clean, token is null ? null : secrets.Protect(token), clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (!saved)
        {
            return Refused(given ? HaSaveOutcome.AccountGone : HaSaveOutcome.TokenRequired);
        }

        logger.HaSourceSaved(current.Id, given);
        return HaSaveOutcome.Saved;
    }

    private HaSaveOutcome Refused(HaSaveOutcome outcome)
    {
        logger.HaSourceRefused(current.Id, outcome);
        return outcome;
    }
}
