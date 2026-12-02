using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Links;

namespace NoMorePaper.Infrastructure.Links;

/// <summary>
/// Links from the setting <c>NoMorePaper:PublicUrl</c>, e.g. <c>https://nomorepaper.tailnet-name.ts.net</c>
/// (ADR-0020: the app is served over https only). Without a valid https address there are no links; that is
/// logged once (3051), when the service is made.
/// </summary>
public sealed class ConfiguredAppLinks : IAppLinks
{
    private readonly Uri? _root;

    /// <param name="publicUrl">The configured address; <c>null</c> or blank when it is not set.</param>
    public ConfiguredAppLinks(string? publicUrl, ILogger<ConfiguredAppLinks> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        if (string.IsNullOrWhiteSpace(publicUrl))
        {
            logger.PublicUrlUnusable("missing");
            return;
        }

        if (!Uri.TryCreate(publicUrl.Trim(), UriKind.Absolute, out var root) || root.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(root.Query) || !string.IsNullOrEmpty(root.Fragment) || !string.IsNullOrEmpty(root.UserInfo))
        {
            logger.PublicUrlUnusable("invalid");
            return;
        }

        // A trailing slash keeps a path base (https://host/nomorepaper) when relative links are resolved.
        _root = root.AbsolutePath.EndsWith('/') ? root : new Uri(root.AbsoluteUri + "/");
    }

    public Uri? Document(Guid id) => _root is null ? null : new Uri(_root, $"dokumente/{id}");
}
