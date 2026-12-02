using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Infrastructure.Calendar;

// The wire: sign-in, time limit, redirects within the calendar service, and the failure classes that hold for
// every request. What a status means for one operation (404, 412, 403) is decided by that operation.
public sealed partial class CalDavClient
{
    private const int MaxRedirects = 3;

    private static readonly HttpMethod s_propfind = new("PROPFIND");
    private static readonly HttpMethod s_report = new("REPORT");
    private static readonly HttpMethod s_mkcalendar = new("MKCALENDAR");

    private async Task<Reply> SendAsync(
        string operation, HttpMethod method, Uri target, CalendarCredentials credentials, Body? body, string? depth,
        CalendarPrecondition? precondition, CancellationToken cancellationToken)
    {
        var authorization = Basic(credentials);
        using var timeout = new CancellationTokenSource(_settings.Timeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            for (var hop = 0; ; hop++)
            {
                // Checked before every request: the credentials go only to the calendar service.
                Trust(target, operation);
                using var request = new HttpRequestMessage(method, target);
                request.Headers.Authorization = authorization;
                if (depth is not null)
                {
                    request.Headers.Add("Depth", depth);
                }

                AddCondition(request, precondition);
                if (body is not null)
                {
                    request.Content = new StringContent(body.Text, Encoding.UTF8, body.MediaType);
                }

                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, linked.Token).ConfigureAwait(false);
                if (IsRedirect(response.StatusCode) && response.Headers.Location is { } location)
                {
                    if (hop == MaxRedirects)
                    {
                        throw Unexpected(operation, "redirects", (int)response.StatusCode);
                    }

                    // .NET would drop the sign-in on a redirect; following it here keeps it, after the check above.
                    target = new Uri(target, location);
                    continue;
                }

                ThrowOnCommonFailure(response, operation);
                string text;
                try
                {
                    text = await response.Content.ReadAsStringAsync(linked.Token).ConfigureAwait(false);
                }
                catch (InvalidOperationException)
                {
                    // An unknown charset in the answer.
                    throw Unexpected(operation, "charset", (int)response.StatusCode);
                }

                return new Reply(response.StatusCode, text, ETagOf(response), target);
            }
        }
        catch (HttpRequestException exception) when (exception.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            // Far larger than a household's calendar answers; waiting does not change it.
            throw Unexpected(operation, "too-large", 0);
        }
        catch (HttpRequestException exception)
        {
            // Neither message nor inner exception are kept: they may name the host; the type of the cause is enough.
            _logger.Unreachable(operation, exception.InnerException?.GetType().Name ?? exception.GetType().Name);
            throw new CalendarException(CalendarProblem.Network, $"The calendar is not reachable ({operation}).");
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            _logger.TimedOut(operation, _settings.Timeout.TotalSeconds);
            throw new CalendarException(CalendarProblem.Network, $"The calendar did not answer in time ({operation}).", exception);
        }
    }

    private static AuthenticationHeaderValue Basic(CalendarCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        // Basic authentication cannot carry a colon in the user name; such an Apple ID cannot sign in.
        if (string.IsNullOrWhiteSpace(credentials.AppleId) || credentials.AppleId.Contains(':', StringComparison.Ordinal)
            || string.IsNullOrEmpty(credentials.AppPassword))
        {
            throw new CalendarException(CalendarProblem.Auth, "The Apple ID or the password is not usable.");
        }

        var pair = Encoding.UTF8.GetBytes($"{credentials.AppleId.Trim()}:{credentials.AppPassword}");
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(pair));
    }

    private static void AddCondition(HttpRequestMessage request, CalendarPrecondition? precondition)
    {
        if (precondition is null)
        {
            return;
        }

        if (precondition.MustBeNew)
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", "*");
        }
        else if (precondition.RequiredETag is { } etag)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }
    }

    private static bool IsRedirect(HttpStatusCode status) => status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found
        or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    // Raw, so an ETag without quotes (seen at some servers) still comes back as the server wrote it.
    private static string? ETagOf(HttpResponseMessage response) =>
        response.Headers.NonValidated.TryGetValues("ETag", out var values) && values.Count > 0 ? values.ToString().Trim() : null;

    // https only, and the host of the root or a sibling under the same parent domain (iCloud hands out
    // pNN-caldav.icloud.com); anything else would send the Apple ID and password elsewhere.
    private void Trust(Uri target, string operation)
    {
        if (target.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(target.UserInfo))
        {
            _logger.ForeignTarget(operation, "scheme");
            throw new CalendarException(CalendarProblem.Protocol, $"The calendar named an address that is not https ({operation}).");
        }

        var host = target.IdnHost;
        if (!string.Equals(host, _settings.Root.IdnHost, StringComparison.OrdinalIgnoreCase)
            && !host.EndsWith("." + _trustedDomain, StringComparison.OrdinalIgnoreCase))
        {
            _logger.ForeignTarget(operation, "host");
            throw new CalendarException(CalendarProblem.Protocol, $"The calendar named an address outside its service ({operation}).");
        }
    }

    private void ThrowOnCommonFailure(HttpResponseMessage response, string operation)
    {
        var status = (int)response.StatusCode;
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            _logger.SignInRefused(operation);
            throw new CalendarException(CalendarProblem.Auth, $"The calendar refused the credentials ({operation}).");
        }

        if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            var retryAfter = RetryAfter(response.Headers.RetryAfter);
            _logger.Throttled(status, operation, retryAfter?.TotalSeconds);
            throw new CalendarException(CalendarProblem.Throttled, $"The calendar asked to slow down ({operation}).", retryAfter: retryAfter);
        }

        // 501 (an operation the server does not offer) and 507 (storage full) are no failures of the server;
        // the operation decides.
        if (status >= 500 && response.StatusCode is not (HttpStatusCode.NotImplemented or HttpStatusCode.InsufficientStorage))
        {
            _logger.ServerFailed(status, operation);
            throw new CalendarException(CalendarProblem.Network, $"The calendar failed on its side ({operation}).");
        }
    }

    private TimeSpan? RetryAfter(RetryConditionHeaderValue? header)
    {
        var wait = header?.Delta ?? (header?.Date is { } date ? date - _time.GetUtcNow() : null);
        return wait is { } span && span < TimeSpan.Zero ? TimeSpan.Zero : wait;
    }

    // 403 and 507 (storage full) are refusals of the request, not a changed protocol.
    private CalendarException Unexpected(string operation, string reason, int statusCode, CalendarProblem? problem = null)
    {
        _logger.UnexpectedAnswer(operation, reason, statusCode);
        return new CalendarException(
            problem ?? (statusCode is (int)HttpStatusCode.Forbidden or (int)HttpStatusCode.InsufficientStorage ? CalendarProblem.Refused : CalendarProblem.Protocol),
            $"The calendar answered unexpectedly ({operation}, {reason}).");
    }

    private sealed record Body(string Text, string MediaType);

    /// <param name="Address">Where the answer came from after redirects; hrefs in it are relative to this.</param>
    private sealed record Reply(HttpStatusCode Status, string Text, string? ETag, Uri Address);
}
