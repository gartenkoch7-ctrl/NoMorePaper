namespace NoMorePaper.Application.Integration;

/// <summary>Limits of API tokens (ADR-0028). Pure logic.</summary>
public static class ApiTokenRules
{
    /// <summary>Most tokens per account: enough for Home Assistant and a few tries, few enough to keep track of.</summary>
    public const int MaxPerAccount = 10;

    /// <summary>Longest name, e.g. "Home Assistant".</summary>
    public const int MaxNameLength = 60;

    /// <summary>The last use is written at most this often, so polling does not write on every request.</summary>
    public static readonly TimeSpan LastUseResolution = TimeSpan.FromHours(1);

    /// <returns>The name to keep, trimmed; <c>null</c> when it is blank, too long or contains control characters.</returns>
    public static string? CleanName(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxNameLength || trimmed.Any(char.IsControl) ? null : trimmed;
    }

    /// <summary>The start of the hour of <paramref name="at"/>, in UTC: the last use as it is stored and shown.</summary>
    public static DateTimeOffset LastUseOf(DateTimeOffset at)
    {
        var utc = at.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % LastUseResolution.Ticks));
    }
}
