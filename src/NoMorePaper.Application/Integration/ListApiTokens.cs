using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Integration;

/// <summary>The signed-in account's API tokens, without the tokens themselves.</summary>
public sealed class ListApiTokens(IApiTokenStore tokens, ICurrentAccount current)
{
    public Task<IReadOnlyList<ApiToken>> ListAsync(CancellationToken cancellationToken) =>
        tokens.ListAsync(current.Id, cancellationToken);
}
