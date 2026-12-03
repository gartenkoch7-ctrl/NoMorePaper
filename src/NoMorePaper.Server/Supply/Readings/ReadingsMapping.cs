using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Readings;

namespace NoMorePaper.Server.Supply.Readings;

/// <summary>From the use cases of the meter values to their DTOs. Pure logic; the DTO enums have the names of the domain ones.</summary>
internal static class ReadingsMapping
{
    public static ReadingDto ToDto(this Reading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        return new ReadingDto(reading.Id, reading.Day, reading.Value, (ReadingSourceDto)reading.Source, reading.NeedsReview, reading.DocumentId);
    }

    public static MeterDto ToDto(this Meter meter)
    {
        ArgumentNullException.ThrowIfNull(meter);
        return new MeterDto(meter.Id, (UnitDto)meter.Unit, meter.Number, meter.KilowattHoursPerCubicMetre);
    }

    public static ContractReadingsDto ToDto(this ContractReadings readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        return new ContractReadingsDto(
            readings.Meter.ContractId,
            readings.Meter.Provider,
            (CommodityDto)readings.Meter.Commodity,
            readings.Meter.Meter.ToDto(),
            [.. readings.Recent.Select(row => new ReadingRowDto(row.Reading.ToDto(), (ReadingStatusDto)row.Status, row.ConflictDay))]);
    }

    public static ReadingSaveResultDto ToSaveResult(this RecordResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var outcome = result.Outcome switch
        {
            RecordOutcome.Added => ReadingSaveOutcomeDto.Added,
            RecordOutcome.Replaced => ReadingSaveOutcomeDto.Replaced,
            RecordOutcome.Kept => ReadingSaveOutcomeDto.Kept,
            RecordOutcome.NeedsConfirmation => ReadingSaveOutcomeDto.NeedsConfirmation,
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Not a stored or asked-back result."),
        };
        var warning = result.Finding?.Kind switch
        {
            PlausibilityKind.LowerThanEarlier => ReadingWarningDto.LowerThanEarlier,
            PlausibilityKind.HigherThanLater => ReadingWarningDto.HigherThanLater,
            PlausibilityKind.UnusuallyLarge => ReadingWarningDto.UnusuallyLarge,
            _ => ReadingWarningDto.None,
        };

        // The stored value of the day stays visible while an odd new one waits for its confirmation.
        return new ReadingSaveResultDto(
            outcome, result.Reading?.ToDto(), warning, result.Finding?.ReferenceDay, result.Finding?.ReferenceValue, result.Conflict);
    }

    public static HaSourceDto ToDto(this HaSourceView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return new HaSourceDto(
            view.BaseAddress,
            view.HasToken,
            [.. view.Mappings.Select(mapping => new HaMappingDto(
                mapping.ContractId, mapping.Provider, (CommodityDto)mapping.Commodity, mapping.Sensor, mapping.Status.ToDto(), mapping.CheckedAt))]);
    }

    public static HaTestResultDto ToDto(this HaTestResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new HaTestResultDto(
            result.Connection.ToDto(),
            [.. result.Sensors],
            [.. result.Mappings.Select(pair => new HaMappingStatusDto(pair.Key, pair.Value.ToDto()))]);
    }

    public static MeterPhotoProposalDto ToDto(this PhotoProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        return new MeterPhotoProposalDto(
            proposal.Status switch
            {
                PhotoProposalStatus.Pending => MeterPhotoStatusDto.Pending,
                PhotoProposalStatus.Found => MeterPhotoStatusDto.Found,
                _ => MeterPhotoStatusDto.NotFound,
            },
            proposal.Value);
    }

    private static HaSensorStatusDto ToDto(this HaSensorStatus status) => (HaSensorStatusDto)status;
}
