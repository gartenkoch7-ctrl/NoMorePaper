namespace NoMorePaper.Contracts.Accounts;

/// <summary>A token just made; <paramref name="Secret"/> is shown this once and never again.</summary>
/// <param name="Secret">The token, <c>nmp_</c> followed by Base32; the app keeps only its SHA-256.</param>
public sealed record ApiTokenCreatedDto(ApiTokenDto Token, string Secret)
{
    // The generated ToString would print the token; nothing may carry it into a log by accident.
    public override string ToString() => nameof(ApiTokenCreatedDto);
}
