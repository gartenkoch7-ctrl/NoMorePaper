using System.Text.RegularExpressions;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>What an address, access token and sensor name must look like. Pure logic.</summary>
public static partial class HaRules
{
    public const int MaxAddressLength = 200;
    public const int MaxTokenLength = 2000;
    public const int MaxSensorLength = 100;

    /// <returns>The address without trailing slash, or <c>null</c> when it is no plain http or https address of a host.</returns>
    public static string? CleanAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address) || address.Length > MaxAddressLength)
        {
            return null;
        }

        return Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https"
            && uri.UserInfo.Length == 0
            && uri.Query.Length == 0
            && uri.Fragment.Length == 0
            && uri.Host.Length > 0
                ? uri.GetLeftPart(UriPartial.Path).TrimEnd('/')
                : null;
    }

    /// <returns>Whether both cleaned addresses name the same scheme, host and port.</returns>
    public static bool SameOrigin(string first, string second) =>
        Uri.TryCreate(first, UriKind.Absolute, out var a) && Uri.TryCreate(second, UriKind.Absolute, out var b)
        && a.Scheme == b.Scheme && string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase) && a.Port == b.Port;

    /// <returns>The token without surrounding blanks, or <c>null</c> when it is empty, too long or has blanks or control characters inside.</returns>
    public static string? CleanToken(string? token)
    {
        var trimmed = token?.Trim();
        return trimmed is { Length: > 0 and <= MaxTokenLength } && !trimmed.Any(character => char.IsControl(character) || char.IsWhiteSpace(character))
            ? trimmed
            : null;
    }

    /// <returns>The entity id of a sensor, e.g. <c>sensor.power_meter</c>, or <c>null</c> when it is none. An empty value is no sensor (<c>null</c>) and valid; test with <see cref="IsSensor"/>.</returns>
    public static string? CleanSensor(string? sensor)
    {
        var trimmed = sensor?.Trim();
        return IsSensor(trimmed) ? trimmed : null;
    }

    public static bool IsSensor(string? sensor) => sensor is { Length: > 0 and <= MaxSensorLength } && Entity().IsMatch(sensor);

    [GeneratedRegex("^sensor\\.[a-z0-9_]+$")]
    private static partial Regex Entity();
}
