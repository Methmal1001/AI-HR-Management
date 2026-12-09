namespace HRManagement.API.Configuration;

public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "llama3.1:8b";
    public string ChatEndpoint { get; set; } = "/api/chat";

    /// <summary>Upper limit for one model call (a cold start on CPU can take a minute).</summary>
    public int TimeoutSeconds { get; set; } = 180;

    /// <summary>
    /// How long Ollama keeps the model in memory after a request. -1 = until Ollama restarts, so the model
    /// and its prompt cache are always ready. Use a duration such as "30m" to free the memory instead.
    /// </summary>
    public string KeepAlive { get; set; } = "-1";

    /// <summary>Context window. Must stay the same for every request, or Ollama reloads the model.</summary>
    public int ContextSize { get; set; } = 4096;

    /// <summary>Maximum tokens per model reply: a tool command is about 20 tokens, a chat reply up to about 100.</summary>
    public int RouterMaxTokens { get; set; } = 120;

    /// <summary>Warm the model and its prompt cache when the API starts.</summary>
    public bool WarmUpOnStartup { get; set; } = true;

    /// <summary>Most rows returned by one attendance / leave query.</summary>
    public int MaxRecordCount { get; set; } = 100;
}
