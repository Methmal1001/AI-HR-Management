using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using HRManagement.API.Configuration;
using Microsoft.Extensions.Options;

namespace HRManagement.API.Services.AI;

public sealed class OllamaService : IOllamaService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly OllamaOptions _options;
    private readonly ILogger<OllamaService> _logger;

    public OllamaService(IHttpClientFactory httpClientFactory, IOptions<OllamaOptions> options, ILogger<OllamaService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    private HttpClient Client()
    {
        var client = _httpClientFactory.CreateClient("Ollama");
        client.Timeout = Timeout.InfiniteTimeSpan;
        return client;
    }

    /// <summary>Ollama accepts keep_alive as a number of seconds (-1 = forever) or a duration string ("30m").</summary>
    private object KeepAlive() =>
        int.TryParse(_options.KeepAlive, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
            ? seconds
            : _options.KeepAlive;

    public async Task<OllamaCompletion> CompleteJsonAsync(string systemPrompt, string userMessage, object jsonSchema, int maxTokens, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

            // The system prompt is always first and byte-for-byte identical, so Ollama reuses its cached
            // evaluation and only reads the short user message (seconds instead of minutes on a CPU).
            var payload = new
            {
                model = _options.Model,
                stream = false,
                keep_alive = KeepAlive(),
                format = jsonSchema,
                options = new
                {
                    temperature = 0,
                    num_ctx = _options.ContextSize,
                    num_predict = maxTokens,
                },
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userMessage },
                },
            };

            using var response = await Client().PostAsJsonAsync(_options.ChatEndpoint, payload, timeout.Token);
            var body = await response.Content.ReadAsStringAsync(timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Ollama chat failed with status {Status}", (int)response.StatusCode);
                return new OllamaCompletion(false, null, "The AI service is temporarily unavailable.");
            }

            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            var content = root.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var c)
                ? c.GetString()
                : null;
            var timings = ReadTimings(root);
            if (timings is not null)
            {
                _logger.LogInformation(
                    "Ollama: {PromptTokens} prompt tokens in {PromptSeconds:N1}s, {OutputTokens} output tokens in {OutputSeconds:N1}s, total {TotalSeconds:N1}s",
                    timings.PromptTokens, timings.PromptSeconds, timings.OutputTokens, timings.OutputSeconds, timings.TotalSeconds);
            }
            return new OllamaCompletion(true, content, null, timings);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Ollama chat timed out after {Seconds}s", _options.TimeoutSeconds);
            return new OllamaCompletion(false, null, "The AI service took too long to respond.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ollama chat request failed");
            return new OllamaCompletion(false, null, "The AI service is temporarily unavailable.");
        }
    }

    private static OllamaTimings? ReadTimings(JsonElement root)
    {
        static long Get(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.TryGetInt64(out var n) ? n : 0;
        if (!root.TryGetProperty("total_duration", out _)) return null;
        return new OllamaTimings(
            (int)Get(root, "prompt_eval_count"), Get(root, "prompt_eval_duration") / 1e9,
            (int)Get(root, "eval_count"), Get(root, "eval_duration") / 1e9,
            Get(root, "total_duration") / 1e9);
    }

    public async Task<bool> IsAvailableAsync(CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            using var response = await Client().GetAsync("/api/tags", timeout.Token);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> IsModelAvailableAsync(CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            using var response = await Client().GetAsync("/api/tags", timeout.Token);
            if (!response.IsSuccessStatusCode) return false;
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            if (!json.RootElement.TryGetProperty("models", out var models)) return false;
            foreach (var model in models.EnumerateArray())
            {
                var name = model.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
                if (string.Equals(name, _options.Model, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
        catch { return false; }
    }
}
