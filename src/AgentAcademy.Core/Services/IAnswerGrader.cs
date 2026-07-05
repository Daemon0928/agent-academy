namespace AgentAcademy.Core.Services;

public record GradeResult(bool Correct, string Feedback);

/// <summary>
/// Grades free-text answers against a model answer. The real implementation (M3)
/// calls an LLM with structured output; until then the null grader marks answers ungraded.
/// </summary>
public interface IAnswerGrader
{
    /// <summary>Returns null when grading is unavailable (answer recorded but excluded from score).</summary>
    Task<GradeResult?> GradeAsync(string prompt, string modelAnswer, string givenAnswer, CancellationToken ct = default);
}

public sealed class NullAnswerGrader : IAnswerGrader
{
    public Task<GradeResult?> GradeAsync(string prompt, string modelAnswer, string givenAnswer, CancellationToken ct = default)
        => Task.FromResult<GradeResult?>(null);
}
