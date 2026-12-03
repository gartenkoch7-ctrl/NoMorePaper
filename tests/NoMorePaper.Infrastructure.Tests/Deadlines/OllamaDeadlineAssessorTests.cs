using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Recognition;
using NoMorePaper.Infrastructure.Tests.Recognition;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>The deadline request over Ollama's HTTP API, with a fake service.</summary>
public sealed class OllamaDeadlineAssessorTests : IDisposable
{
    private static readonly OllamaSettings s_settings = new(new Uri("http://ollama.test/"), OllamaSettings.DefaultModel, TimeSpan.FromSeconds(30), 4);

    private static readonly DateOnly s_documentDate = new(2026, 11, 20);

    private const string Excerpts = "Rechnung Nr. 4711\r\nBitte zahlen Sie 84,20 EUR bis zum 15.12.2026.";

    private readonly FakeOllamaHandler _ollama = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _ollama.Dispose();

    [Fact]
    public async Task Assess_AsksLikeRecognition_WithTheExcerpts_AndReadsTheAnswer()
    {
        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer(
            """{"deadlines":[{"kind":"Zahlung","date":"2026-12-15","relative":null,"time":null,"what":"Rechnung bezahlen","amount":84.2,"currency":"EUR"}]}"""));
        var log = new RecordingLogger<OllamaDeadlineAssessor>();

        var answer = await Assessor(logger: log).AssessAsync(Excerpts, "Stadtwerke Musterstadt", s_documentDate, Ct);

        var candidate = Assert.Single(answer.Candidates);
        Assert.Equal((DeadlineKind.Payment, new DateOnly(2026, 12, 15), "Rechnung bezahlen", 84.2m), (candidate.Kind, candidate.Date, candidate.What, candidate.Amount?.Value));
        var (path, body) = Assert.Single(_ollama.Requests);
        Assert.Equal("/api/chat", path);
        Assert.Equal(
            (OllamaSettings.DefaultModel, OllamaRecognizer.ContextTokens, OllamaDeadlineAssessor.AnswerTokens, OllamaRecognizer.KeepAlive, 0),
            ((string?)body["model"], (int?)body["options"]!["num_ctx"], (int?)body["options"]!["num_predict"], (string?)body["keep_alive"], (int?)body["options"]!["temperature"]));
        Assert.Equal(["deadlines"], body["format"]!["required"]!.AsArray().Select(node => (string?)node));
        var user = (string?)body["messages"]![1]!["content"];
        Assert.Contains("Absender: Stadtwerke Musterstadt\nDokumentdatum: 2026-11-20\n", user, StringComparison.Ordinal);
        Assert.Contains("<<<\nRechnung Nr. 4711\nBitte zahlen Sie 84,20 EUR bis zum 15.12.2026.\n>>>", user, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", user, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", (string?)body["messages"]![0]!["content"], StringComparison.Ordinal);
        Assert.Equal([3450], log.EventIds);
    }

    [Fact]
    public async Task Assess_NamesAnUnknownSender()
    {
        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer("""{"deadlines":[]}"""));

        Assert.Empty((await Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct)).Candidates);

        Assert.Contains("Absender: unbekannt\n", (string?)_ollama.Requests[0].Body["messages"]![1]!["content"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheLongestExcerpts_FitIntoTheContext()
    {
        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer("""{"deadlines":[]}"""));
        var excerpts = new string('x', Application.Deadlines.DeadlineHints.MaxExcerptLength);

        await Assessor().AssessAsync(excerpts, new string('A', 120), s_documentDate, Ct);

        // Fits even at 2 characters per token, far fewer than German text has.
        var messages = _ollama.Requests[0].Body["messages"]!;
        var promptChars = ((string)messages[0]!["content"]!).Length + ((string)messages[1]!["content"]!).Length;
        Assert.True(promptChars <= 2 * (OllamaRecognizer.ContextTokens - OllamaDeadlineAssessor.AnswerTokens), $"{promptChars} characters");
    }

    [Fact]
    public async Task AnAnswerAfterACutInput_FailsTheRequest()
    {
        var full = OllamaRecognizer.ContextTokens - OllamaDeadlineAssessor.AnswerTokens + 1;
        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer("""{"deadlines":[]}""", promptEvalCount: full));

        await Assert.ThrowsAsync<InvalidDataException>(() => Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct));
    }

    [Fact]
    public async Task ARefusingUnreachableCutOrConfusedService_FailsTheRequest()
    {
        _ollama.Reply(HttpStatusCode.InternalServerError);
        await Assert.ThrowsAsync<RecognitionException>(() => Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct));

        _ollama.Reply(_ => throw new HttpRequestException("refused", new System.Net.Sockets.SocketException()));
        await Assert.ThrowsAsync<RecognitionException>(() => Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct));

        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer("""{"deadlines":[{"kind":"Zah""", "length"));
        await Assert.ThrowsAsync<InvalidDataException>(() => Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct));

        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer("""{"fristen":[]}"""));
        await Assert.ThrowsAsync<InvalidDataException>(() => Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct));
    }

    [Fact]
    public async Task ASlowService_TimesOut()
    {
        _ollama.Reply(async token =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Assert.ThrowsAsync<TimeoutException>(
            () => Assessor(s_settings with { Timeout = TimeSpan.FromMilliseconds(50) }).AssessAsync(Excerpts, null, s_documentDate, Ct));
    }

    private OllamaDeadlineAssessor Assessor(OllamaSettings? settings = null, ILogger<OllamaDeadlineAssessor>? logger = null) =>
        new(
            new HttpClient(_ollama, disposeHandler: false) { BaseAddress = s_settings.Endpoint },
            settings ?? s_settings,
            new LlmGate(TimeProvider.System, NullLogger<LlmGate>.Instance),
            TimeProvider.System,
            logger ?? NullLogger<OllamaDeadlineAssessor>.Instance);
}
