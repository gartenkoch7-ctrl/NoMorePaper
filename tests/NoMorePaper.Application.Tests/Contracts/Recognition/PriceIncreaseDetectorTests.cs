using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts.Recognition;

public sealed class PriceIncreaseDetectorTests
{
    private static readonly Guid s_contract = Guid.CreateVersion7();
    private static readonly ContractReading s_letter = ContractSamples.LetterReading;

    [Fact]
    public void Detect_ComparesTheLettersOldAndNewPrices()
    {
        var increase = PriceIncreaseDetector.Detect(s_letter, []);

        Assert.Equal(
            new PriceIncrease(ContractSamples.NewPricesFrom, 0.312m, 0.359m, 12.5m, 13.9m, PriceBasis.PerMonth, ContractSamples.CancelBy),
            increase);
    }

    [Fact]
    public void Detect_TakesThePreviousTariff_WhenTheLetterNamesNoOldPrices()
    {
        var tariffs = new[]
        {
            ContractSamples.Tariff(s_contract, new DateOnly(2025, 1, 1), 0.30m, 12m),
            ContractSamples.Tariff(s_contract, new DateOnly(2026, 1, 1), 0.33m, 12m),
        };
        var letter = s_letter with { OldWorkingPrice = null, OldBasePrice = null };

        var increase = PriceIncreaseDetector.Detect(letter, tariffs);

        Assert.Equal((0.33m, 12m, 13.9m), (increase!.OldWorkingPrice, increase.OldBasePrice, increase.NewBasePrice));
    }

    [Fact]
    public void Detect_IgnoresATariffFromTheDayOfTheChange()
    {
        var tariffs = new[] { ContractSamples.Tariff(s_contract, ContractSamples.NewPricesFrom, 0.20m, 5m) };

        Assert.Null(PriceIncreaseDetector.Detect(s_letter with { OldWorkingPrice = null, OldBasePrice = null }, tariffs));
    }

    [Fact]
    public void Detect_FindsARiseOfTheBasePriceAlone_ComparedPerYear()
    {
        var letter = s_letter with
        {
            WorkingPrice = new PrintedPrice(31.20m, true, PriceBasis.PerUnit),
            BasePrice = new PrintedPrice(160m, false, PriceBasis.PerYear),
        };

        var increase = PriceIncreaseDetector.Detect(letter, []);

        // 12,50 per month is 150 per year; the old price is shown per year like the new one.
        Assert.Equal((0.312m, 0.312m, 150m, 160m, (PriceBasis?)PriceBasis.PerYear), (increase!.OldWorkingPrice, increase.NewWorkingPrice, increase.OldBasePrice, increase.NewBasePrice, increase.BaseBasis));
    }

    [Fact]
    public void Detect_FindsNothing_WhenPricesFall()
    {
        var letter = s_letter with
        {
            WorkingPrice = new PrintedPrice(29.90m, true, PriceBasis.PerUnit),
            BasePrice = new PrintedPrice(12.50m, false, PriceBasis.PerMonth),
        };

        Assert.Null(PriceIncreaseDetector.Detect(letter, []));
    }

    [Fact]
    public void Detect_ComparesNetLetterPricesGross_WithTheTariff()
    {
        var tariffs = new[] { ContractSamples.Tariff(s_contract, new DateOnly(2026, 1, 1), 0.357m, 13.09m) };
        var letter = s_letter with
        {
            OldWorkingPrice = null,
            OldBasePrice = null,
            Gross = false,
            WorkingPrice = new PrintedPrice(30m, true, PriceBasis.PerUnit),
            BasePrice = new PrintedPrice(11m, false, PriceBasis.PerMonth),
        };

        // Net 30 ct and 11 EUR are gross 35.7 ct and 13.09 EUR: the same prices, no increase.
        Assert.Null(PriceIncreaseDetector.Detect(letter, tariffs));
    }

    [Fact]
    public void Detect_FindsNothing_ForNetPricesWithoutVat_OrWithoutDay_OrInABill()
    {
        Assert.Null(PriceIncreaseDetector.Detect(s_letter with { Gross = false, VatPercent = null }, []));
        Assert.Null(PriceIncreaseDetector.Detect(s_letter with { PricesFrom = null }, []));
        Assert.Null(PriceIncreaseDetector.Detect(s_letter with { Kind = ContractDocumentKind.Bill }, []));
        Assert.Null(PriceIncreaseDetector.Detect(s_letter with { WorkingPrice = null, BasePrice = null }, []));
    }

    [Fact]
    public void Detect_LetsTheSpecialCancellationRunUntilTheDayBefore_WhenTheLetterNamesNone()
    {
        var increase = PriceIncreaseDetector.Detect(s_letter with { CancelBy = null }, []);

        Assert.Equal(new DateOnly(2026, 12, 31), increase!.CancelBy);
    }

    [Fact]
    public void Detect_FindsNothing_WithoutAnyOldPrice() =>
        Assert.Null(PriceIncreaseDetector.Detect(s_letter with { OldWorkingPrice = null, OldBasePrice = null }, []));
}
