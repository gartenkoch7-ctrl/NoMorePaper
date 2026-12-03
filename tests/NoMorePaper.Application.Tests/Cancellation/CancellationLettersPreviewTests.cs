using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Cancellation;
using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Application.Tests.Contracts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Cancellation;

/// <summary>The special cancellation letter names the price increase also when its hint is dismissed or past the display window (M6 review).</summary>
public sealed class CancellationLettersPreviewTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ThePriceIncreaseLetter_UsesTheNewestAlert_DismissedOrOld(bool dismissed)
    {
        var answer = await PreviewAsync(dismissed, CancellationKind.PriceIncrease);

        Assert.Contains("15.01.2026", answer.Letter!.Text, StringComparison.Ordinal);
        Assert.Equal(new DateOnly(2026, 1, 15), answer.Letter.PriceNoticeFrom);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnyKind_CarriesTheDateOfTheNewestPriceNotice(bool dismissed)
    {
        var answer = await PreviewAsync(dismissed, CancellationKind.Ordinary);

        Assert.Equal(new DateOnly(2026, 1, 15), answer.Letter!.PriceNoticeFrom);
        Assert.DoesNotContain("15.01.2026", answer.Letter.Text, StringComparison.Ordinal);
    }

    private static async Task<CancellationAnswer> PreviewAsync(bool dismissed, CancellationKind kind)
    {
        var store = new FakeContractStore();
        var current = new FakeCurrentAccount();
        var contract = UtilityContract.Create(current.Id, isPrivate: false, Commodity.Electricity, "Stadtwerke", null, s_now);
        store.AddBundle(new ContractBundle(contract, Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, s_now), [], []));
        var alert = new PriceAlertView(Guid.CreateVersion7(), contract.Id, new DateOnly(2026, 1, 15), 0.3m, 0.4m, null, null, null, "EUR", null, null);
        if (dismissed)
        {
            store.DismissedPriceAlert = alert;
        }
        else
        {
            store.PriceAlert = alert;
        }

        var letters = new CancellationLetters(
            store, new ContractGuard(store, current, new RecordingLogger<ContractGuard>()), null!, null!, current, new FixedClock(s_now),
            new RecordingLogger<CancellationLetters>());
        var sender = new SenderProfile(new PostalAddress("Anna Beispiel", "Musterweg 12", "12345", "Beispielstadt"), null);

        return await letters.PreviewAsync(contract.Id, kind, sender, Ct);
    }
}
