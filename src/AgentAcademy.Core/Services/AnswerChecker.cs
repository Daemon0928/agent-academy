using System.Text.Json;
using AgentAcademy.Core.Entities;

namespace AgentAcademy.Core.Services;

public static class AnswerChecker
{
    /// <summary>
    /// Checks a single/multi choice answer (selected option indices) against the question's CorrectJson.
    /// Order-insensitive set comparison.
    /// </summary>
    public static bool CheckChoice(Question question, IReadOnlyCollection<int> selected)
    {
        if (question.Type == QuestionType.FreeText)
            throw new InvalidOperationException("Free-text answers are graded by the AI grader, not AnswerChecker.");

        var correct = JsonSerializer.Deserialize<List<int>>(question.CorrectJson) ?? [];
        return correct.Count == selected.Count && correct.ToHashSet().SetEquals(selected);
    }

    public static List<int> CorrectIndices(Question question) =>
        JsonSerializer.Deserialize<List<int>>(question.CorrectJson) ?? [];

    public static string ModelAnswer(Question question) =>
        question.Type == QuestionType.FreeText
            ? JsonSerializer.Deserialize<string>(question.CorrectJson) ?? ""
            : "";
}
