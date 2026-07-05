using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

namespace AgentAcademy.Infrastructure.Ai;

/// <summary>
/// Minimal IChatClient over the Gemini REST API (generateContent / streamGenerateContent).
/// Hand-rolled on purpose: zero extra dependencies and full control over the wire format.
/// </summary>
public sealed class GeminiChatClient(string model, string apiKey, HttpClient? http = null) : IChatClient
{
    private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http = http ?? new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var request = BuildRequest(messages, options);
        using var response = await _http.PostAsJsonAsync(
            $"{BaseUrl}/{model}:generateContent?key={apiKey}", request, Json, cancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<GeminiResponse>(Json, cancellationToken);
        var text = body?.Candidates?.FirstOrDefault()?.Content?.Parts?
            .Select(p => p.Text).Where(t => t is not null).FirstOrDefault() ?? "";

        return new ChatResponse(new ChatMessage(ChatRole.Assistant, text));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var request = BuildRequest(messages, options);
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"{BaseUrl}/{model}:streamGenerateContent?alt=sse&key={apiKey}")
        {
            Content = JsonContent.Create(request, options: Json),
        };
        using var response = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (!line.StartsWith("data: ", StringComparison.Ordinal)) continue;
            var payload = line[6..];
            if (payload is "[DONE]") yield break;

            GeminiResponse? chunk;
            try { chunk = JsonSerializer.Deserialize<GeminiResponse>(payload, Json); }
            catch (JsonException) { continue; }

            var text = chunk?.Candidates?.FirstOrDefault()?.Content?.Parts?
                .Select(p => p.Text).Where(t => t is not null).FirstOrDefault();
            if (!string.IsNullOrEmpty(text))
                yield return new ChatResponseUpdate(ChatRole.Assistant, text);
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() => _http.Dispose();

    private static GeminiRequest BuildRequest(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        var list = messages.ToList();
        var system = string.Join("\n\n", list.Where(m => m.Role == ChatRole.System).Select(m => m.Text));

        return new GeminiRequest
        {
            SystemInstruction = string.IsNullOrEmpty(system)
                ? null
                : new GeminiContent { Parts = [new GeminiPart { Text = system }] },
            Contents = list
                .Where(m => m.Role != ChatRole.System)
                .Select(m => new GeminiContent
                {
                    Role = m.Role == ChatRole.Assistant ? "model" : "user",
                    Parts = [new GeminiPart { Text = m.Text }],
                })
                .ToList(),
            GenerationConfig = new GeminiGenerationConfig
            {
                MaxOutputTokens = options?.MaxOutputTokens,
                Temperature = options?.Temperature,
            },
        };
    }

    // Wire format DTOs
    private sealed class GeminiRequest
    {
        public GeminiContent? SystemInstruction { get; set; }
        public List<GeminiContent> Contents { get; set; } = [];
        public GeminiGenerationConfig? GenerationConfig { get; set; }
    }

    private sealed class GeminiGenerationConfig
    {
        public int? MaxOutputTokens { get; set; }
        public float? Temperature { get; set; }
    }

    private sealed class GeminiContent
    {
        public string? Role { get; set; }
        public List<GeminiPart> Parts { get; set; } = [];
    }

    private sealed class GeminiPart
    {
        public string? Text { get; set; }
    }

    private sealed class GeminiResponse
    {
        public List<GeminiCandidate>? Candidates { get; set; }
    }

    private sealed class GeminiCandidate
    {
        public GeminiContent? Content { get; set; }
    }
}
