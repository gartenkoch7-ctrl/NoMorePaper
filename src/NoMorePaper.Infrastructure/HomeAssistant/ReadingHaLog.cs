using Microsoft.Extensions.Logging;

namespace NoMorePaper.Infrastructure.HomeAssistant;

/// <summary>
/// Log events of the Home Assistant client for meter values (Infrastructure 3490–3494, docs/kb/telemetrie.md): fixed
/// words only, never the address, the sensor or the access token.
/// </summary>
internal static partial class ReadingHaLog
{
    [LoggerMessage(EventId = 3490, Level = LogLevel.Warning, Message = "Home Assistant did not answer: {Reason}")]
    public static partial void HaNotReachable(this ILogger logger, string reason);

    [LoggerMessage(EventId = 3491, Level = LogLevel.Warning, Message = "Home Assistant answered with an unexpected status code {StatusCode}")]
    public static partial void HaUnexpectedStatus(this ILogger logger, int statusCode);

    [LoggerMessage(EventId = 3492, Level = LogLevel.Warning, Message = "Home Assistant sent an answer that is no list of states")]
    public static partial void HaUnreadableAnswer(this ILogger logger);
}
