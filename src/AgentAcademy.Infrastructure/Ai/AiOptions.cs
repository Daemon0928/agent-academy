namespace AgentAcademy.Infrastructure.Ai;

public class AiOptions
{
    public const string Section = "Ai";

    /// <summary>"none" | "ollama" | "gemini"</summary>
    public string Provider { get; set; } = "none";
    public string Model { get; set; } = "";
    /// <summary>Ollama endpoint; ignored for gemini.</summary>
    public string? Endpoint { get; set; }
    /// <summary>Gemini API key — supply via env var Ai__ApiKey, never in appsettings.</summary>
    public string? ApiKey { get; set; }
    public AiBudgetOptions Budget { get; set; } = new();

    public bool Enabled => !string.Equals(Provider, "none", StringComparison.OrdinalIgnoreCase);
}

public class AiBudgetOptions
{
    public int TutorMessagesPerDay { get; set; } = 20;
    public int GradingsPerDay { get; set; } = 20;
}
