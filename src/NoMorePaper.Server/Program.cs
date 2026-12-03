using NoMorePaper.Server.Accounts;
using NoMorePaper.Server.Classification;
using NoMorePaper.Server.Contracts;
using NoMorePaper.Server.Composition;
using NoMorePaper.Server.Deadlines;
using NoMorePaper.Server.Documents;
using NoMorePaper.Server.Editing;
using NoMorePaper.Server.Inputs;
using NoMorePaper.Server.Integration;
using NoMorePaper.Server.Search;
using NoMorePaper.Server.Security;
using NoMorePaper.Server.Trash;

var builder = WebApplication.CreateBuilder(args);
builder.AddServer();

var app = builder.Build();

// First: everything after it sees the scheme and host the browser used, not the proxy's.
app.UseForwardedHeaders();

// The host filter (AllowedHosts) already ran: only the configured names reach this point.
app.UseMiddleware<CrossSiteRequestGuard>();

// Explicit, so they run after the two checks above and not where the host would add them by default.
app.UseAuthentication();
app.UseAuthorization();

// The WASM client (incl. _framework) is served by MapStaticAssets; UseBlazorFrameworkFiles must not
// be added on top of it, it breaks the _framework endpoints with HTTP 500 in .NET 10.
app.MapStaticAssets();
app.MapHealthChecks("/health");

// Every API route requires sign-in unless it opts out (setup, login, invitation and reset links).
var api = app.MapGroup("/api").RequireAuthorization();
api.MapAccountEndpoints();
api.MapDocumentEndpoints();
api.MapDocumentTextEndpoints();
api.MapSearchEndpoints();
api.MapClassificationEndpoints();
api.MapPreferencesEndpoints();
api.MapOwnerCheckEndpoints();
api.MapInputStatusEndpoints();
api.MapMailSettingsEndpoints();
api.MapSplitSuggestionEndpoints();
api.MapTrashEndpoints();
api.MapEditingEndpoints();
api.MapDeadlineEndpoints();
api.MapContractEndpoints();
NoMorePaper.Server.Check24.Check24Endpoints.MapCheck24Endpoints(api);
NoMorePaper.Server.Cancellation.CancellationEndpoints.MapCancellationEndpoints(api);
NoMorePaper.Server.Calendar.CalendarEndpoints.MapCalendarEndpoints(api);
NoMorePaper.Server.Supply.Readings.ReadingsEndpoints.MapReadingEndpoints(api);
NoMorePaper.Server.Supply.History.HistoryEndpoints.MapHistoryEndpoints(api);
NoMorePaper.Server.Supply.Alerts.AlertsEndpoints.MapAlertsEndpoints(api);

// The token API /api/v1 is a group of its own beside /api: API token only, never the cookie (ADR-0028).
app.MapApiTokens(api);
NoMorePaper.Server.Supply.Readings.ReadingsApiV1.MapReadingsV1(app);
app.MapFallbackToFile("index.html");

await app.RunAsync();

// Lets the integration tests start the real server (WebApplicationFactory<Program>).
public partial class Program;
