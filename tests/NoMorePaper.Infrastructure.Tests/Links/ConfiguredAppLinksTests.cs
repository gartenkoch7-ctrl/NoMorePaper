using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Links;
using NoMorePaper.Infrastructure.Composition;
using NoMorePaper.Infrastructure.Links;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Links;

public sealed class ConfiguredAppLinksTests
{
    private static readonly Guid s_document = Guid.Parse("0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b");

    [Theory]
    [InlineData("https://nomorepaper.tailnet-name.ts.net", "https://nomorepaper.tailnet-name.ts.net/dokumente/0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData(" https://nomorepaper.tailnet-name.ts.net/ ", "https://nomorepaper.tailnet-name.ts.net/dokumente/0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData("https://host.example:8443/nomorepaper", "https://host.example:8443/nomorepaper/dokumente/0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    public void Document_LinksToTheViewer_BelowTheAddress(string publicUrl, string expected)
    {
        var logger = new RecordingLogger<ConfiguredAppLinks>();

        var link = new ConfiguredAppLinks(publicUrl, logger).Document(s_document);

        Assert.Equal(new Uri(expected), link);
        Assert.Empty(logger.EventIds);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://nomorepaper.tailnet-name.ts.net")]
    [InlineData("nomorepaper.tailnet-name.ts.net")]
    [InlineData("/dokumente")]
    [InlineData("https://host.example/?a=1")]
    [InlineData("https://user:secret@host.example")]
    public void WithoutAValidHttpsAddress_ThereAreNoLinks_AndThatIsLoggedOnce(string? publicUrl)
    {
        var logger = new RecordingLogger<ConfiguredAppLinks>();
        var links = new ConfiguredAppLinks(publicUrl, logger);

        Assert.Null(links.Document(s_document));
        Assert.Null(links.Document(Guid.CreateVersion7()));
        Assert.Equal([3051], logger.EventIds);
        Assert.DoesNotContain(logger.Messages, message => message.Contains("secret", StringComparison.Ordinal));
    }

    [Fact]
    public void TheComposition_ReadsTheSetting()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [InfrastructureSettings.PublicUrlKey] = "https://nmp.example" })
            .Build();
        using var provider = new ServiceCollection().AddLogging().AddInfrastructure(configuration).BuildServiceProvider();

        var links = provider.GetRequiredService<IAppLinks>();

        Assert.Equal(new Uri($"https://nmp.example/dokumente/{s_document}"), links.Document(s_document));
        Assert.Same(links, provider.GetRequiredService<IAppLinks>());
    }
}
