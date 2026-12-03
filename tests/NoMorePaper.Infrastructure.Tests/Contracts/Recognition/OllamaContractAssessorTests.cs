using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Contracts.Recognition;
using NoMorePaper.Infrastructure.Recognition;
using NoMorePaper.Infrastructure.Tests.Recognition;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>The contract request over Ollama's HTTP API, with a fake service.</summary>
public sealed class OllamaContractAssessorTests : IDisposable
{
    private static readonly OllamaSettings s_settings = new(new Uri("http://ollama.test/"), OllamaSettings.DefaultModel, TimeSpan.FromSeconds(30), 4);

    private static readonly DateOnly s_documentDate = new(2026, 11, 20);

    private const string Excerpts = "Jahresabrechnung Strom\r\nArbeitspreis 31,20 ct/kWh, Grundpreis 12,50 EUR/Monat";

    private const string Answer = """
        {"documentKind":"Rechnung","commodity":"Strom","provider":"Stadtwerke Musterstadt","contractNumber":null,"meterNumber":null,
        "periodStart":null,"periodEnd":null,"consumption":null,"consumptionUnit":null,"meterReadings":[],
        "workingPrice":{"amount":31.2,"unit":"ct"},"basePrice":{"amount":12.5,"unit":"EUR","per":"Monat"},
        "pricesFrom":null,"oldWorkingPrice":null,"oldBasePrice":null,"cancelBy":null,"gross":true,"vatPercent":null}
        """;

    private readonly FakeOllamaHandler _ollama = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _ollama.Dispose();

    [Fact]
    public async Task Assess_AsksLikeRecognition_WithTheExcerpts_AndReadsTheAnswer()
    {
        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer(Answer));
        var log = new RecordingLogger<OllamaContractAssessor>();

        var reading = await Assessor(logger: log).AssessAsync(Excerpts, "Stadtwerke Musterstadt", s_documentDate, Ct);

        Assert.Equal((ContractDocumentKind.Bill, Commodity.Electricity, 0.312m, 12.5m), (reading.Kind, reading.Commodity, reading.WorkingPrice!.Euros, reading.BasePrice!.Euros));
        var (path, body) = Assert.Single(_ollama.Requests);
        Assert.Equal("/api/chat", path);
        Assert.Equal(
            (OllamaSettings.DefaultModel, OllamaRecognizer.ContextTokens, OllamaContractAssessor.AnswerTokens, OllamaRecognizer.KeepAlive, 0, 1),
            ((string?)body["model"], (int?)body["options"]!["num_ctx"], (int?)body["options"]!["num_predict"], (string?)body["keep_alive"],
                (int?)body["options"]!["temperature"], (int?)body["options"]!["seed"]));
        Assert.Contains("meterReadings", body["format"]!["required"]!.AsArray().Select(node => (string?)node));
        var user = (string?)body["messages"]![1]!["content"];
        Assert.Contains("Absender: Stadtwerke Musterstadt\nDokumentdatum: 2026-11-20\n", user, StringComparison.Ordinal);
        Assert.Contains("<<<\nJahresabrechnung Strom\nArbeitspreis 31,20 ct/kWh, Grundpreis 12,50 EUR/Monat\n>>>", user, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", user, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", (string?)body["messages"]![0]!["content"], StringComparison.Ordinal);
        Assert.Equal([3470], log.EventIds);
    }

    [Fact]
    public async Task TheLongestExcerpts_FitIntoTheContext()
    {
        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer(Answer));
        var excerpts = new string('x', ContractHints.MaxExcerptLength);

        await Assessor().AssessAsync(excerpts, new string('A', 120), s_documentDate, Ct);

        // Fits even at 2 characters per token, far fewer than German text has.
        var messages = _ollama.Requests[0].Body["messages"]!;
        var promptChars = ((string)messages[0]!["content"]!).Length + ((string)messages[1]!["content"]!).Length;
        Assert.True(promptChars <= 2 * (OllamaRecognizer.ContextTokens - OllamaContractAssessor.AnswerTokens), $"{promptChars} characters");
    }

    [Fact]
    public async Task AnAnswerAfterACutInput_FailsTheRequest()
    {
        var full = OllamaRecognizer.ContextTokens - OllamaContractAssessor.AnswerTokens + 1;
        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer(Answer, promptEvalCount: full));

        await Assert.ThrowsAsync<InvalidDataException>(() => Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct));
    }

    [Fact]
    public async Task ARefusingUnreachableCutOrConfusedService_FailsTheRequest()
    {
        _ollama.Reply(HttpStatusCode.InternalServerError);
        await Assert.ThrowsAsync<RecognitionException>(() => Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct));

        _ollama.Reply(_ => throw new HttpRequestException("refused", new System.Net.Sockets.SocketException()));
        await Assert.ThrowsAsync<RecognitionException>(() => Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct));

        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer("""{"documentKind":"Rech""", "length"));
        await Assert.ThrowsAsync<InvalidDataException>(() => Assessor().AssessAsync(Excerpts, null, s_documentDate, Ct));

        _ollama.Reply(HttpStatusCode.OK, FakeOllamaHandler.ChatAnswer("""{"art":"Rechnung"}"""));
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

    private OllamaContractAssessor Assessor(OllamaSettings? settings = null, ILogger<OllamaContractAssessor>? logger = null) =>
        new(
            new HttpClient(_ollama, disposeHandler: false) { BaseAddress = s_settings.Endpoint },
            settings ?? s_settings,
            new LlmGate(TimeProvider.System, NullLogger<LlmGate>.Instance),
            TimeProvider.System,
            logger ?? NullLogger<OllamaContractAssessor>.Instance);
}
