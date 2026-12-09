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

    /// <summary>
    /// Model that reads the data the tools returned and writes the answer in its own words (streamed to the page).
    /// It is a different model from <see cref="Model"/> on purpose: each loaded model keeps its own prompt cache,
    /// so the planner's long instructions are never pushed out of the cache by the writer (and vice versa).
    /// Leave empty to answer with the built-in templates only (fastest, no second model call).
    /// </summary>
    public string WriterModel { get; set; } = "qwen2.5:3b";

    /// <summary>Longest written answer, in tokens (about 0.75 words each).</summary>
    public int WriterMaxTokens { get; set; } = 220;

    /// <summary>
    /// Most characters of database facts the writer reads per answer. Reading is the slow part on a CPU
    /// (roughly 1 second per 100-200 characters), so the facts are compact and the full list stays in the table.
    /// </summary>
    public int FactsMaxChars { get; set; } = 2500;

    /// <summary>Warm the model and its prompt cache when the API starts.</summary>
    public bool WarmUpOnStartup { get; set; } = true;

    /// <summary>Most rows returned by one attendance / leave query.</summary>
    public int MaxRecordCount { get; set; } = 100;
}
