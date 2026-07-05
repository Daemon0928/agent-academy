using System.Text.Json;
using AgentAcademy.Core.Services;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace AgentAcademy.Infrastructure.Ai;

/// <summary>
/// Grades free-text quiz answers by asking the LLM for a strict-JSON verdict
/// against the question's model answer.
/// </summary>
public class LlmAnswerGrader(IChatClient chat, ILogger<LlmAnswerGrader> log) : IAnswerGrader
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string SystemPrompt =
        """
        You grade a student's short free-text answer for a software-engineering course on LLMs and agents.
        Compare the student's answer to the model answer. The student does not need identical wording —
        grade on whether the key ideas of the model answer are present and no serious misconception is stated.
        Respond with ONLY a JSON object, no markdown fences, in exactly this shape:
        {"correct": true|false, "feedback": "1-3 sentences telling the student what was right and what was missing"}
        """;

    public async Task<GradeResult?> GradeAsync(
        string prompt, string modelAnswer, string givenAnswer, CancellationToken ct = default)
    {
        var user =
            $"""
            QUESTION:
            {prompt}

            MODEL ANSWER:
            {modelAnswer}

            STUDENT ANSWER:
            {givenAnswer}
            """;

        try
        {
            var response = await chat.GetResponseAsync(
                [new ChatMessage(ChatRole.System, SystemPrompt), new ChatMessage(ChatRole.User, user)],
                new ChatOptions { MaxOutputTokens = 300, Temperature = 0 },
                ct);

            return ParseVerdict(response.Text);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "AI grading failed; answer will be recorded ungraded");
            return null;
        }
    }

    /// <summary>Parses the model's JSON verdict, tolerating markdown fences and surrounding prose.</summary>
    public static GradeResult? ParseVerdict(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;

        try
        {
            var doc = JsonSerializer.Deserialize<Verdict>(text[start..(end + 1)], Json);
            if (doc is null) return null;
            return new GradeResult(doc.Correct, doc.Feedback ?? "");
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Verdict(bool Correct, string? Feedback);
}
