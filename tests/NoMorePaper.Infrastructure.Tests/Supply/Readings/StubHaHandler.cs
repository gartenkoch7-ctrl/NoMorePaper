using System.Net;
using System.Text;

namespace NoMorePaper.Infrastructure.Tests.Supply.Readings;

/// <summary>Stands in for Home Assistant: answers with what the test sets and keeps what was asked. Never reaches a network.</summary>
internal sealed class StubHaHandler(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
{
    public List<(Uri Url, string? Authorization)> Requests { get; } = [];

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add((request.RequestUri!, request.Headers.Authorization?.ToString()));
        return Task.FromResult(reply(request));
    }
}
