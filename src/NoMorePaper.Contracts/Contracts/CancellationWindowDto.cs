namespace NoMorePaper.Contracts.Contracts;

/// <summary>The next chance to cancel: arriving by <paramref name="LastDay"/>, the contract ends with <paramref name="EndsOn"/>.</summary>
public sealed record CancellationWindowDto(DateOnly LastDay, DateOnly EndsOn);
