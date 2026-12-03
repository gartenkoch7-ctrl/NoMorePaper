using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Infrastructure.Supply.Readings;

/// <summary>A meter with the facts of its contract that the stores need (a query projection).</summary>
internal sealed class VisibleMeterRow
{
    public required Meter Meter { get; init; }

    public Guid ContractId { get; init; }

    public string Provider { get; init; } = "";

    public Commodity Commodity { get; init; }
}
