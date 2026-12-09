namespace HRManagement.API.Services.AI;

/// <summary>Result of one model call. <see cref="Content"/> is null when the call failed.</summary>
public sealed record OllamaCompletion(bool Success, string? Content, string? Error, OllamaTimings? Timings = null);

/// <summary>Ollama's own timings, used for logging and tuning.</summary>
public sealed record OllamaTimings(int PromptTokens, double PromptSeconds, int OutputTokens, double OutputSeconds, double TotalSeconds);

public interface IOllamaService
{
    /// <summary>
    /// One non-streaming chat call: a fixed system prompt (cached by Ollama between requests), one user message,
    /// and a JSON schema the reply must follow.
    /// </summary>
    Task<OllamaCompletion> CompleteJsonAsync(string systemPrompt, string userMessage, object jsonSchema, int maxTokens, CancellationToken ct);

    /// <summary>
    /// A streaming chat call with any model: <paramref name="onDelta"/> receives the text as it is written.
    /// Content holds the whole text at the end (also when the call stopped early with an error, if any text came).
    /// </summary>
    Task<OllamaCompletion> StreamChatAsync(string model, string systemPrompt, string userMessage, int maxTokens,
        Func<string, Task> onDelta, CancellationToken ct);

    Task<bool> IsAvailableAsync(CancellationToken ct);
    Task<bool> IsModelAvailableAsync(CancellationToken ct);

    /// <summary>Whether a given model is downloaded in Ollama.</summary>
    Task<bool> IsModelAvailableAsync(string model, CancellationToken ct);
}
