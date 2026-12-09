using HRManagement.API.Configuration;
using Microsoft.Extensions.Options;

namespace HRManagement.API.Services.AI;

/// <summary>
/// Loads the model and fills Ollama's prompt cache with the router's system prompt when the API starts, and
/// again just after midnight (the prompt's last line holds today's date). Without this, the first question
/// after a start pays for reading the whole prompt (about a minute on a CPU).
/// </summary>
public sealed class AIWarmUpService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly OllamaOptions _options;
    private readonly ILogger<AIWarmUpService> _logger;

    public AIWarmUpService(IServiceScopeFactory scopes, IOptions<OllamaOptions> options, ILogger<AIWarmUpService> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.WarmUpOnStartup) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                await WarmUpAsync(stoppingToken);
                var now = SriLankaTime.Now;
                var nextMidnight = new DateTimeOffset(now.Date.AddDays(1).AddMinutes(1), now.Offset);
                await Task.Delay(nextMidnight - now, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task WarmUpAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var ollama = scope.ServiceProvider.GetRequiredService<IOllamaService>();
        if (!await ollama.IsModelAvailableAsync(ct))
        {
            _logger.LogInformation("AI warm-up skipped: Ollama or model {Model} is not available", _options.Model);
            return;
        }

        _logger.LogInformation("AI warm-up: loading {Model} and caching the assistant prompt...", _options.Model);
        var result = await ollama.CompleteJsonAsync(
            AIQuestionRouter.SystemPrompt(SriLankaTime.Today), "hello", AIQuestionRouter.Schema(), 8, ct);
        _logger.LogInformation("AI warm-up {Outcome} in {Seconds:N1}s", result.Success ? "finished" : "failed", result.Timings?.TotalSeconds ?? 0);

        // The answer writer is a second model with its own prompt cache.
        if (string.IsNullOrWhiteSpace(_options.WriterModel)) return;
        if (!await ollama.IsModelAvailableAsync(_options.WriterModel, ct))
        {
            _logger.LogWarning("AI writer model {Model} is not downloaded (run: ollama pull {Model}); answers use templates", _options.WriterModel, _options.WriterModel);
            return;
        }
        var writer = await ollama.StreamChatAsync(_options.WriterModel, AIAnswerWriter.SystemPrompt,
            "FACTS\nSummary: warm-up.\n\nQUESTION: ready?", 4, _ => Task.CompletedTask, ct);
        _logger.LogInformation("AI writer warm-up ({Model}) {Outcome} in {Seconds:N1}s", _options.WriterModel,
            writer.Success ? "finished" : "failed", writer.Timings?.TotalSeconds ?? 0);
    }
}
