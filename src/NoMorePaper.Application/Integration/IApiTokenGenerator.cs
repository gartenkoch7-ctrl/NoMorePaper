namespace NoMorePaper.Application.Integration;

/// <summary>Creates new API tokens from a cryptographic random source.</summary>
public interface IApiTokenGenerator
{
    /// <summary>A new token of the form <see cref="ApiTokenSecret"/> describes.</summary>
    string NewToken();
}
