using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AgentAcademy.Tests;

public class QuizFlowTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public QuizFlowTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Database:Path", Path.Combine(Path.GetTempPath(), $"aa-quiz-{Guid.NewGuid():N}.db"));
            b.UseSetting("Ai:Provider", "none"); // keep tests hermetic — no live Ollama
        });
    }

    [Fact]
    public async Task Quiz_payload_never_leaks_correct_answers()
    {
        var client = _factory.CreateClient();
        var raw = await client.GetStringAsync("/api/modules/p0-m1-tokens/quiz");

        using var doc = JsonDocument.Parse(raw);
        var questions = doc.RootElement.GetProperty("questions");
        Assert.True(questions.GetArrayLength() >= 8);
        foreach (var q in questions.EnumerateArray())
        {
            Assert.False(q.TryGetProperty("correct", out _));
            Assert.False(q.TryGetProperty("correctJson", out _));
            Assert.False(q.TryGetProperty("modelAnswer", out _));
            Assert.False(q.TryGetProperty("explanation", out _));
        }
    }

    [Fact]
    public async Task Full_attempt_flow_scores_graded_questions_only()
    {
        var client = _factory.CreateClient();

        // q1 correct index is 2 (single), q3 correct is [0,1,2,3] (multi), q9 is freetext
        var started = await client.PostAsync("/api/quiz/p0-m1-quiz/attempts", null);
        var attemptId = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("attemptId").GetInt32();

        // correct single answer
        var f1 = await Answer(client, attemptId, new { questionSlug = "p0-m1-q1", selected = new[] { 2 } });
        Assert.True(f1.GetProperty("graded").GetBoolean());
        Assert.True(f1.GetProperty("correct").GetBoolean());
        Assert.Equal(2, f1.GetProperty("correctOptions")[0].GetInt32());

        // wrong multi answer
        var f2 = await Answer(client, attemptId, new { questionSlug = "p0-m1-q3", selected = new[] { 0, 1 } });
        Assert.False(f2.GetProperty("correct").GetBoolean());

        // freetext: ungraded with the NullAnswerGrader, must return model answer
        var f3 = await Answer(client, attemptId, new { questionSlug = "p0-m1-q9", text = "Because output is sequential." });
        Assert.False(f3.GetProperty("graded").GetBoolean());
        Assert.False(string.IsNullOrEmpty(f3.GetProperty("modelAnswer").GetString()));

        // duplicate answer rejected
        var dup = await client.PostAsJsonAsync($"/api/quiz/attempts/{attemptId}/answers",
            new { questionSlug = "p0-m1-q1", selected = new[] { 0 } });
        Assert.Equal(HttpStatusCode.BadRequest, dup.StatusCode);

        // finish: 1 of 2 graded correct => 50%; freetext excluded
        var finished = await client.PostAsync($"/api/quiz/attempts/{attemptId}/finish", null);
        var result = await finished.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(50, result.GetProperty("score").GetInt32());
        Assert.Equal(3, result.GetProperty("total").GetInt32());
        Assert.Equal(2, result.GetProperty("graded").GetInt32());

        // best score shows up in curriculum
        var curriculum = await client.GetFromJsonAsync<JsonElement>("/api/curriculum");
        var module = curriculum[0].GetProperty("modules")[0];
        Assert.Equal(50, module.GetProperty("bestScore").GetInt32());
    }

    [Fact]
    public async Task Answering_someone_elses_attempt_is_not_found()
    {
        var clientA = _factory.CreateClient();
        var clientB = _factory.CreateClient();

        var started = await clientA.PostAsync("/api/quiz/p0-m1-quiz/attempts", null);
        var attemptId = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("attemptId").GetInt32();

        var response = await clientB.PostAsJsonAsync($"/api/quiz/attempts/{attemptId}/answers",
            new { questionSlug = "p0-m1-q1", selected = new[] { 2 } });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<JsonElement> Answer(HttpClient client, int attemptId, object body)
    {
        var response = await client.PostAsJsonAsync($"/api/quiz/attempts/{attemptId}/answers", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
