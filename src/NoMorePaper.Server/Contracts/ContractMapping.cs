using NoMorePaper.Application.Contracts;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Contracts.Costs;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Server.Contracts;

/// <summary>
/// Maps the contracts of Application and Domain to the Contracts DTOs and back. Pure logic. The DTO enums carry the
/// names of the domain enums (both are stored and sent by name), so a member is mapped by its name.
/// </summary>
internal static class ContractMapping
{
    public static ContractListDto ToListDto(this ContractList list) =>
        new([.. list.Contracts.Select(view => new ContractSummaryDto(view.ToContractDto(), view.CurrentTariff?.ToTariffDto()))],
            [.. list.Costs.Select(line => new ContractCostDto(Named<CommodityDto>(line.Commodity), line.Year, line.Cost.ToMoneyDto(), line.Estimated))]);

    public static ContractDetailDto ToDetailDto(this ContractDetail detail) =>
        new(detail.View.ToContractDto(),
            detail.View.CurrentTariff?.ToTariffDto(),
            [.. detail.Documents.Select(document => new ContractDocumentDto(document.DocumentId, document.Title, document.ReceivedAt, document.Suggested))],
            [.. detail.Years.Select(ToYearDto)],
            detail.PriceAlert?.ToDto(),
            detail.CancellationDeadlineId);

    public static ContractDto ToContractDto(this ContractView view)
    {
        var contract = view.Contract;
        return new ContractDto(
            contract.Id,
            Named<CommodityDto>(contract.Commodity),
            contract.Provider,
            contract.ContractNumber,
            Named<ContractStateDto>(contract.State),
            contract.IsPrivate,
            view.CanEdit,
            contract.Term is { } term ? new ContractTermDto(term.Start, term.InitialMonths, term.RenewalMonths) : null,
            contract.Notice is { } notice ? new NoticePeriodDto(notice.Value, Named<NoticeUnitDto>(notice.Unit)) : null,
            contract.MonthlyPrepayment?.ToMoneyDto(),
            contract.TargetPrice,
            contract.EndedOn,
            view.NextCancellation is { } window ? new CancellationWindowDto(window.LastDay, window.EndsOn) : null,
            view.Meter is { } meter ? new MeterDto(meter.Id, Named<UnitDto>(meter.Unit), meter.Number, meter.KilowattHoursPerCubicMetre) : null);
    }

    public static TariffDto ToTariffDto(this Tariff tariff) =>
        new(tariff.Id,
            tariff.ValidFrom,
            tariff.ValidTo,
            Named<UnitDto>(tariff.Unit),
            new PriceComponentDto(tariff.WorkingPrice.Amount, Named<PriceBasisDto>(tariff.WorkingPrice.Basis)),
            new PriceComponentDto(tariff.BasePrice.Amount, Named<PriceBasisDto>(tariff.BasePrice.Basis)),
            tariff.Currency,
            tariff.IncludesVat,
            tariff.VatRate,
            tariff.BonusNote,
            tariff.NeedsReview,
            tariff.DocumentId);

    public static MoneyDto ToMoneyDto(this Money money) => new(money.Value, money.Currency);

    /// <summary>The values of a request; <c>null</c> for a value the domain refuses or an unknown enum member.</summary>
    public static ContractEdit? ToEdit(this ContractSaveDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (!Enum.IsDefined(dto.Commodity) || (dto.Notice is { } named && !Enum.IsDefined(named.Unit)))
        {
            return null;
        }

        try
        {
            return new ContractEdit(
                Named<Commodity>(dto.Commodity),
                dto.Provider,
                dto.ContractNumber,
                dto.IsPrivate,
                dto.Term is { } term ? new ContractTerm(term.Start, term.InitialMonths, term.RenewalMonths) : null,
                dto.Notice is { } notice ? new NoticePeriod(notice.Value, Named<NoticeUnit>(notice.Unit)) : null,
                dto.MonthlyPrepayment is { } money ? new Money(money.Value, money.Currency) : null,
                dto.TargetPrice);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static ContractYearDto ToYearDto(ContractYearCost year) =>
        new(year.Year, year.Consumption, year.Cost.ToMoneyDto(), year.Estimated);

    private static PriceAlertDto ToDto(this PriceAlertView alert) =>
        new(alert.Id, alert.ContractId, alert.EffectiveFrom, alert.OldWorkingPrice, alert.NewWorkingPrice, alert.OldBasePrice, alert.NewBasePrice,
            alert.BaseBasis is { } basis ? Named<PriceBasisDto>(basis) : null, alert.Currency, alert.DeadlineId, alert.DocumentId);

    private static TTo Named<TTo>(Enum member)
        where TTo : struct, Enum =>
        Enum.Parse<TTo>(member.ToString());
}
