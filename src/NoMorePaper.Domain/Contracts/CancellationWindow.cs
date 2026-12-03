namespace NoMorePaper.Domain.Contracts;

/// <summary>The next chance to cancel: arriving by <paramref name="LastDay"/>, the contract ends with <paramref name="EndsOn"/>.</summary>
/// <param name="LastDay">The last day a cancellation may arrive; the deadline "Kündigung" (M5) is due then.</param>
/// <param name="EndsOn">The last day of the contract after that cancellation.</param>
public sealed record CancellationWindow(DateOnly LastDay, DateOnly EndsOn);
