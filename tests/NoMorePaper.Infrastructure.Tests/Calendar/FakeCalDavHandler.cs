using System.Net;
using System.Text;

namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>
/// Stands in for a CalDAV service: answers each request with the next queued reply and keeps what was sent.
/// Never reaches a network.
/// </summary>
internal sealed class FakeCalDavHandler : HttpMessageHandler
{
    private readonly Queue<Func<CancellationToken, Task<HttpResponseMessage>>> _replies = new();

    public List<SentRequest> Requests { get; } = [];

    public FakeCalDavHandler Reply(HttpStatusCode status, string body = "", Action<HttpResponseMessage>? headers = null)
    {
        _replies.Enqueue(_ =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/xml") };
            headers?.Invoke(response);
            return Task.FromResult(response);
        });
        return this;
    }

    public FakeCalDavHandler MultiStatus(string body) => Reply(HttpStatusCode.MultiStatus, body);

    public FakeCalDavHandler Reply(Func<CancellationToken, Task<HttpResponseMessage>> reply)
    {
        _replies.Enqueue(reply);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new SentRequest(
            request.Method.Method,
            request.RequestUri!,
            request.Headers.Authorization?.ToString(),
            Header(request, "Depth"),
            Header(request, "If-Match"),
            Header(request, "If-None-Match"),
            request.Content?.Headers.ContentType?.MediaType,
            body));
        return await _replies.Dequeue()(cancellationToken);
    }

    private static string? Header(HttpRequestMessage request, string name) =>
        request.Headers.NonValidated.TryGetValues(name, out var values) ? values.ToString() : null;

    /// <summary>A request as the fake received it.</summary>
    public sealed record SentRequest(
        string Method, Uri Uri, string? Authorization, string? Depth, string? IfMatch, string? IfNoneMatch, string? MediaType, string? Body);
}
