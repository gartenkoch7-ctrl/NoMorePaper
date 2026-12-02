using Microsoft.Extensions.Logging;

namespace NoMorePaper.Infrastructure.Links;

/// <summary>Log events of links into the app (Infrastructure 3051, docs/kb/telemetrie.md); never the address itself.</summary>
internal static partial class LinksLog
{
    [LoggerMessage(EventId = 3051, Level = LogLevel.Warning, Message = "The public address of the app is {Problem}; calendar events and the integration API go without links to documents")]
    public static partial void PublicUrlUnusable(this ILogger logger, string problem);
}
