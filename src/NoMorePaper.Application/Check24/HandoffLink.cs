using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Check24;

/// <summary>The CHECK24 address the dialog shows word for word before the user opens it (ADR-0029).</summary>
/// <param name="Address">
/// The exact address that opens in the user's browser: filled in for <see cref="HandoffOutcome.Prefilled"/>, the empty
/// comparison for <see cref="HandoffOutcome.Fallback"/>, <c>null</c> otherwise.
/// </param>
/// <param name="YearlyKilowattHours">
/// The consumption in whole kWh; <c>null</c> when not given, not valid or without comparison. An invalid postcode keeps it.
/// </param>
/// <param name="PostalCode">The postcode as it goes into the address (trimmed); <c>null</c> when not given or not valid.</param>
/// <param name="ConversionFactor">kWh per m³ the gas consumption was converted with; <c>null</c> when nothing was converted.</param>
/// <param name="IsApproximation">The conversion used the approximation of 10 kWh per m³: the user should check the value.</param>
/// <param name="Problem">For <see cref="HandoffOutcome.Invalid"/>: the first value that is not valid; otherwise <c>null</c>.</param>
public sealed record HandoffLink(
    HandoffOutcome Outcome,
    Commodity Commodity,
    Uri? Address,
    int? YearlyKilowattHours,
    string? PostalCode,
    decimal? ConversionFactor,
    bool IsApproximation,
    HandoffProblem? Problem);
