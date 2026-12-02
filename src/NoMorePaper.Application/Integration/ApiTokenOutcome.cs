namespace NoMorePaper.Application.Integration;

/// <summary>How creating or revoking an API token ended.</summary>
public enum ApiTokenOutcome
{
    /// <summary>Created or revoked.</summary>
    Done,

    /// <summary>The name is blank, too long or contains control characters.</summary>
    InvalidName,

    /// <summary>The account has <see cref="ApiTokenRules.MaxPerAccount"/> tokens already.</summary>
    LimitReached,

    /// <summary>The account has no token with this id.</summary>
    NotFound,

    /// <summary>The account was removed while its session is still valid.</summary>
    AccountGone,
}
