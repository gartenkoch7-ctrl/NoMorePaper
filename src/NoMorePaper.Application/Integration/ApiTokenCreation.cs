namespace NoMorePaper.Application.Integration;

/// <summary>The result of <see cref="CreateApiToken"/>; <see cref="Secret"/> exists only here and is shown once.</summary>
public sealed class ApiTokenCreation
{
    private ApiTokenCreation(ApiTokenOutcome outcome, ApiToken? token, string? secret)
    {
        Outcome = outcome;
        Token = token;
        Secret = secret;
    }

    public ApiTokenOutcome Outcome { get; }

    /// <summary>The stored token; set when <see cref="Outcome"/> is <see cref="ApiTokenOutcome.Done"/>.</summary>
    public ApiToken? Token { get; }

    /// <summary>The token itself; set when <see cref="Outcome"/> is <see cref="ApiTokenOutcome.Done"/>, never stored.</summary>
    public string? Secret { get; }

    public static ApiTokenCreation Created(ApiToken token, string secret) => new(ApiTokenOutcome.Done, token, secret);

    public static ApiTokenCreation Refused(ApiTokenOutcome outcome) =>
        outcome == ApiTokenOutcome.Done ? throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Not a refusal.") : new(outcome, null, null);

    // Nothing may carry the token into a log by accident.
    public override string ToString() => $"{nameof(ApiTokenCreation)} {Outcome}";
}
