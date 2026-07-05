using AgentAcademy.Core.Entities;
using AgentAcademy.Core.Services;

namespace AgentAcademy.Tests;

public class AnswerCheckerTests
{
    private static Question Choice(QuestionType type, string correctJson) => new()
    {
        Slug = "q",
        Type = type,
        Prompt = "p",
        CorrectJson = correctJson,
    };

    [Fact]
    public void Single_correct_option_matches() =>
        Assert.True(AnswerChecker.CheckChoice(Choice(QuestionType.Single, "[2]"), [2]));

    [Fact]
    public void Single_wrong_option_fails() =>
        Assert.False(AnswerChecker.CheckChoice(Choice(QuestionType.Single, "[2]"), [1]));

    [Fact]
    public void Multi_is_order_insensitive() =>
        Assert.True(AnswerChecker.CheckChoice(Choice(QuestionType.Multi, "[0,1,3]"), [3, 0, 1]));

    [Fact]
    public void Multi_partial_selection_fails() =>
        Assert.False(AnswerChecker.CheckChoice(Choice(QuestionType.Multi, "[0,1,3]"), [0, 1]));

    [Fact]
    public void Multi_extra_selection_fails() =>
        Assert.False(AnswerChecker.CheckChoice(Choice(QuestionType.Multi, "[0,1]"), [0, 1, 2]));

    [Fact]
    public void Freetext_goes_to_ai_grader_not_checker() =>
        Assert.Throws<InvalidOperationException>(() =>
            AnswerChecker.CheckChoice(Choice(QuestionType.FreeText, "\"model answer\""), [0]));

    [Fact]
    public void Model_answer_deserializes_for_freetext() =>
        Assert.Equal("model answer", AnswerChecker.ModelAnswer(Choice(QuestionType.FreeText, "\"model answer\"")));
}
