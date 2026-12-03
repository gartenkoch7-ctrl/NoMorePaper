using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;

namespace NoMorePaper.Infrastructure.HomeAssistant;

/// <summary>
/// The REST API of the household's Home Assistant: <c>GET /api/states</c> lists the sensors, <c>GET /api/states/{entity}</c>
/// reads one (long-lived access token as bearer). Only the address the person entered is contacted; failures become a
/// <see cref="HaSensorStatus"/>, nothing from the answer except numbers and units is kept or logged.
/// </summary>
public sealed class ReadingHaClient(HttpClient http, ILogger<ReadingHaClient> logger) : IHaClient
{
    private const int MaxSensors = 2000;

    public async Task<HaProbe> ListSensorsAsync(Uri baseAddress, string accessToken, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(Url(baseAddress, "api/states"), accessToken, cancellationToken).ConfigureAwait(false);
        if (response.Failure is { } failure)
        {
            // A list that is not found means the address is no Home Assistant.
            return new HaProbe(failure == HaSensorStatus.SensorMissing ? HaSensorStatus.Unreachable : failure, []);
        }

        try
        {
            using var document = await JsonDocument.ParseAsync(response.Body!, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                logger.HaUnreadableAnswer();
                return new HaProbe(HaSensorStatus.Unreachable, []);
            }

            var sensors = document.RootElement.EnumerateArray()
                .Select(state => (Id: Text(state, "entity_id"), State: Text(state, "state")))
                .Where(state => HaRules.IsSensor(state.Id) && ParseNumber(state.State) is not null)
                .Select(state => state.Id!)
                .Order(StringComparer.Ordinal)
                .Take(MaxSensors)
                .ToList();
            return new HaProbe(HaSensorStatus.Connected, sensors);
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            logger.HaUnreadableAnswer();
            return new HaProbe(HaSensorStatus.Unreachable, []);
        }
    }

    public async Task<HaSensorValue> ReadAsync(Uri baseAddress, string accessToken, string sensor, CancellationToken cancellationToken)
    {
        if (!HaRules.IsSensor(sensor))
        {
            return new HaSensorValue(HaSensorStatus.SensorMissing, null, null);
        }

        using var response = await SendAsync(Url(baseAddress, "api/states/" + sensor), accessToken, cancellationToken).ConfigureAwait(false);
        if (response.Failure is { } failure)
        {
            return new HaSensorValue(failure, null, null);
        }

        try
        {
            using var document = await JsonDocument.ParseAsync(response.Body!, cancellationToken: cancellationToken).ConfigureAwait(false);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new HaSensorValue(HaSensorStatus.NotANumber, null, null);
            }

            var unit = root.TryGetProperty("attributes", out var attributes) && attributes.ValueKind == JsonValueKind.Object
                ? Text(attributes, "unit_of_measurement")
                : null;
            return ParseNumber(Text(root, "state")) is { } value
                ? new HaSensorValue(HaSensorStatus.Connected, value, unit)
                : new HaSensorValue(HaSensorStatus.NotANumber, null, unit);
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            return new HaSensorValue(HaSensorStatus.NotANumber, null, null);
        }
    }

    private static Uri Url(Uri baseAddress, string path) =>
        new($"{baseAddress.GetLeftPart(UriPartial.Path).TrimEnd('/')}/{path}", UriKind.Absolute);

    private static string? Text(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    // Home Assistant always writes a point as decimal separator, whatever the language of the person.
    private static decimal? ParseNumber(string? state) =>
        decimal.TryParse(state, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    private async Task<Answer> SendAsync(Uri url, string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        try
        {
            // The whole body is read here, so the 15 s timeout and the size limit of the client apply to it too.
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return new Answer(response, null, await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false));
            }

            var status = response.StatusCode;
            response.Dispose();
            return new Answer(null, FailureOf(status), null);
        }
        catch (HttpRequestException exception)
        {
            // The exception text may quote the address; only its kind is kept.
            logger.HaNotReachable(exception.HttpRequestError.ToString());
            return new Answer(null, HaSensorStatus.Unreachable, null);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.HaNotReachable("timeout");
            return new Answer(null, HaSensorStatus.Unreachable, null);
        }
    }

    private HaSensorStatus FailureOf(HttpStatusCode status)
    {
        switch (status)
        {
            case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden:
                return HaSensorStatus.Rejected;
            case HttpStatusCode.NotFound:
                // The list answers 404 only where the address is not a Home Assistant; a sensor that is missing answers 404 as well.
                return HaSensorStatus.SensorMissing;
            default:
                logger.HaUnexpectedStatus((int)status);
                return HaSensorStatus.Unreachable;
        }
    }

    private sealed class Answer(HttpResponseMessage? response, HaSensorStatus? failure, Stream? body) : IDisposable
    {
        public HaSensorStatus? Failure { get; } = failure;

        public Stream? Body { get; } = body;

        public void Dispose()
        {
            Body?.Dispose();
            response?.Dispose();
        }
    }
}
