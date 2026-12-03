using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Infrastructure.Recognition;

namespace NoMorePaper.Infrastructure.Contracts.Recognition;

/// <summary>
/// <see cref="IContractAssessor"/> over the same Ollama as recognition (<c>/api/chat</c> with
/// <see cref="ContractsSchema"/>), through the <see cref="LlmGate"/> with the priority of recognition: the contract
/// stage holds a job's lock like recognition does. The same model and context size as recognition, so Ollama never
/// reloads the model between the stages (ADR-0024).
/// </summary>
/// <remarks>Owns its <see cref="HttpClient"/>, whose own time limit is off: each call sets its own.</remarks>
public sealed class OllamaContractAssessor(
    HttpClient http, OllamaSettings settings, LlmGate gate, TimeProvider time, ILogger<OllamaContractAssessor> logger)
    : IContractAssessor, IDisposable
{
    /// <summary>
    /// Room for the answer: every field with four meter values and all prices takes about 350 tokens with Ollama's
    /// whitespace; the cap stops a runaway generation, and a cut answer would fail every attempt alike (temperature 0).
    /// </summary>
    public const int AnswerTokens = 700;

    public async Task<ContractReading> AssessAsync(string excerpts, string? correspondent, DateOnly documentDate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(excerpts);

        // Waiting for other requests must end while the job's lock still covers a whole request.
        using var lease = await gate.EnterAsync(LlmPriority.Recognition, OllamaRecognizer.MaxWait(settings), cancellationToken).ConfigureAwait(false);
        var started = time.GetTimestamp();
        var (content, promptCount) = await AskAsync(Request(excerpts, correspondent, documentDate), cancellationToken).ConfigureAwait(false);
        var reading = ContractsAnswer.Parse(content);
        var elapsedMs = (long)time.GetElapsedTime(started).TotalMilliseconds;
        logger.ContractAssessed(
            excerpts.Length, promptCount, elapsedMs, reading.Kind, reading.MeterValues.Count, reading.WorkingPrice is not null || reading.BasePrice is not null);
        return reading;
    }

    public void Dispose() => http.Dispose();

    // Only for the log and the context check: a missing or odd value never fails an otherwise good answer.
    private static int PromptCount(JsonElement root) =>
        root.TryGetProperty("prompt_eval_count", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) ? count : 0;

    private async Task<(string Content, int PromptCount)> AskAsync(JsonObject body, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(settings.Timeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        var started = time.GetTimestamp();
        try
        {
            using var response = await http.PostAsJsonAsync("api/chat", body, linked.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                logger.ServiceRefused((int)response.StatusCode);
                throw new RecognitionException($"LLM service answered {(int)response.StatusCode}");
            }

            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(linked.Token).ConfigureAwait(false), cancellationToken: linked.Token).ConfigureAwait(false);
            var root = json.RootElement;
            OllamaLog.RequestDuration.Record(time.GetElapsedTime(started).TotalSeconds);
            var reason = root.TryGetProperty("done_reason", out var done) && done.ValueKind == JsonValueKind.String ? done.GetString() : null;
            if (reason != "stop"
                || !root.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object
                || !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.String)
            {
                logger.AnswerUnusable(reason == "length" ? "done-reason-length" : "no-content");
                throw new InvalidDataException("The answer of the model is incomplete.");
            }

            var promptCount = PromptCount(root);
            if (promptCount + AnswerTokens > OllamaRecognizer.ContextTokens)
            {
                // Ollama cuts a too long input silently from its start, rules included; such an answer is no reading.
                logger.ContextFull(promptCount, OllamaRecognizer.ContextTokens);
                throw new InvalidDataException("The excerpts did not fit into the context of the model.");
            }

            return (content.GetString() ?? string.Empty, promptCount);
        }
        catch (HttpRequestException exception)
        {
            // The message may name the host; the type of the cause is enough.
            logger.ServiceUnreachable(exception.InnerException?.GetType().Name ?? exception.GetType().Name);
            throw new RecognitionException("LLM service not reachable", exception);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            logger.TimedOut(settings.Timeout.TotalSeconds);
            throw new TimeoutException($"The model did not answer within {settings.Timeout.TotalSeconds} s.");
        }
        catch (JsonException exception)
        {
            logger.AnswerUnusable("invalid-response");
            throw new InvalidDataException("LLM service answer is no JSON", exception);
        }
    }

    private JsonObject Request(string excerpts, string? correspondent, DateOnly documentDate)
    {
        var options = new JsonObject
        {
            ["temperature"] = 0,
            ["seed"] = 1,

            // Like recognition: another context size would make Ollama load the model again.
            ["num_ctx"] = OllamaRecognizer.ContextTokens,
            ["num_predict"] = AnswerTokens,
        };
        if (settings.NumThread > 0)
        {
            options["num_thread"] = settings.NumThread;
        }

        return new JsonObject
        {
            ["model"] = settings.Model,
            ["stream"] = false,
            ["keep_alive"] = OllamaRecognizer.KeepAlive,
            ["format"] = ContractsSchema.Create(),
            ["options"] = options,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = ContractsPrompt.System },
                new JsonObject { ["role"] = "user", ["content"] = ContractsPrompt.User(excerpts, correspondent, documentDate) }),
        };
    }
}
