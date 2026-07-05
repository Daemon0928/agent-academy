using AgentAcademy.Infrastructure.Ai;

namespace AgentAcademy.Tests;

public class LlmAnswerGraderTests
{
    [Fact]
    public void ParseVerdict_reads_clean_json()
    {
        var result = LlmAnswerGrader.ParseVerdict("""{"correct": true, "feedback": "Nailed it."}""");
        Assert.NotNull(result);
        Assert.True(result.Correct);
        Assert.Equal("Nailed it.", result.Feedback);
    }

    [Fact]
    public void ParseVerdict_tolerates_markdown_fences_and_prose()
    {
        var result = LlmAnswerGrader.ParseVerdict(
            "Sure! Here is the verdict:\n```json\n{\"correct\": false, \"feedback\": \"Missing the key idea.\"}\n```");
        Assert.NotNull(result);
        Assert.False(result.Correct);
        Assert.Equal("Missing the key idea.", result.Feedback);
    }

    [Theory]
    [InlineData("I cannot grade this answer.")]
    [InlineData("{not valid json}")]
    [InlineData("")]
    public void ParseVerdict_returns_null_for_garbage(string text)
    {
        Assert.Null(LlmAnswerGrader.ParseVerdict(text));
    }
}
