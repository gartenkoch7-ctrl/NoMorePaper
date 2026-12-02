using System.Text.Json;

namespace NoMorePaper.Server.Deadlines;

/// <summary>
/// Reads the JSON body of a deadline request strictly: every property of the record must be present (an optional one
/// as <c>null</c>). The default binding would turn a missing kind into the first enum value, a missing adoption into
/// <c>Automatic</c>, and so change more than the client meant.
/// </summary>
internal static class DeadlineRequestBody
{
    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true };

    /// <returns>The body, or <c>null</c> for one that is missing, not JSON, malformed or lacks a property.</returns>
    public static async Task<T?> ReadAsync<T>(HttpRequest request, CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.HasJsonContentType())
        {
            return null;
        }

        try
        {
            return await request.ReadFromJsonAsync<T>(s_json, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or BadHttpRequestException)
        {
            return null;
        }
    }
}
