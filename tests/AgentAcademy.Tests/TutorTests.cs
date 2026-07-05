using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentAcademy.Tests;

public class TutorTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public TutorTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private WebApplicationFactory<Program> WithFakeAi(string reply, int tutorBudget = 20, int gradingBudget = 20) =>
        _factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Database:Path", Path.Combine(Path.GetTempPath(), $"aa-tutor-{Guid.NewGuid():N}.db"));
            b.UseSetting("Ai:Provider", "ollama");
            b.UseSetting("Ai:Model", "fake");
            b.UseSetting("Ai:Budget:TutorMessagesPerDay", tutorBudget.ToString());
            b.UseSetting("Ai:Budget:GradingsPerDay", gradingBudget.ToString());
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<IChatClient>();
                s.AddSingleton<IChatClient>(new FakeChatClient(reply));
            });
        });

    [Fact]
    public async Task Tutor_returns_503_when_ai_disabled()
    {
        var factory = _factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Database:Path", Path.Combine(Path.GetTempPath(), $"aa-tutor-{Guid.NewGuid():N}.db"));
            b.UseSetting("Ai:Provider", "none"); // override appsettings.Development.json
        });
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/tutor/p0-m1-l1", new { message = "hi" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

        var history = await client.GetFromJsonAsync<JsonElement>("/api/tutor/p0-m1-l1/history");
        Assert.False(history.GetProperty("enabled").GetBoolean());
    }

    [Fact]
    public async Task Tutor_streams_sse_and_persists_history()
    {
        var factory = WithFakeAi("Tokens are subword units.");
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/tutor/p0-m1-l1", new { message = "What is a token?" });
        response.EnsureSuccessStatusCode();
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("data: ", body);
        Assert.Contains("data: [DONE]", body);

        // Both messages persisted, assistant reply fully accumulated
        var history = await client.GetFromJsonAsync<JsonElement>("/api/tutor/p0-m1-l1/history");
        var messages = history.GetProperty("messages");
        Assert.Equal(2, messages.GetArrayLength());
        Assert.Equal("user", messages[0].GetProperty("role").GetString());
        Assert.Equal("What is a token?", messages[0].GetProperty("content").GetString());
        Assert.Equal("assistant", messages[1].GetProperty("role").GetString());
        Assert.Equal("Tokens are subword units.", messages[1].GetProperty("content").GetString());

        // One tutor message consumed from the budget
        Assert.Equal(19, history.GetProperty("remaining").GetInt32());
    }

    [Fact]
    public async Task Tutor_rejects_empty_message_and_unknown_lesson()
    {
        var factory = WithFakeAi("irrelevant");
        var client = factory.CreateClient();

        var empty = await client.PostAsJsonAsync("/api/tutor/p0-m1-l1", new { message = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        var missing = await client.PostAsJsonAsync("/api/tutor/no-such-lesson", new { message = "hi" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Tutor_budget_exhaustion_returns_429()
    {
        var factory = WithFakeAi("ok", tutorBudget: 1);
        var client = factory.CreateClient();

        var first = await client.PostAsJsonAsync("/api/tutor/p0-m1-l1", new { message = "one" });
        first.EnsureSuccessStatusCode();

        var second = await client.PostAsJsonAsync("/api/tutor/p0-m1-l1", new { message = "two" });
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
    }

    [Fact]
    public async Task Freetext_answer_is_ai_graded_when_enabled()
    {
        var factory = WithFakeAi("""{"correct": true, "feedback": "Good: output tokens are generated sequentially."}""");
        var client = factory.CreateClient();

        var started = await client.PostAsync("/api/quiz/p0-m1-quiz/attempts", null);
        var attemptId = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("attemptId").GetInt32();

        var response = await client.PostAsJsonAsync($"/api/quiz/attempts/{attemptId}/answers",
            new { questionSlug = "p0-m1-q9", text = "Because output is generated one token at a time." });
        response.EnsureSuccessStatusCode();

        var feedback = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(feedback.GetProperty("graded").GetBoolean());
        Assert.True(feedback.GetProperty("correct").GetBoolean());
        Assert.Contains("sequentially", feedback.GetProperty("feedback").GetString());
    }

    [Fact]
    public async Task Freetext_grading_budget_exhaustion_records_ungraded()
    {
        var factory = WithFakeAi("""{"correct": true, "feedback": "ok"}""", gradingBudget: 1);
        var client = factory.CreateClient();

        var started = await client.PostAsync("/api/quiz/p0-m1-quiz/attempts", null);
        var attemptId = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("attemptId").GetInt32();

        var first = await client.PostAsJsonAsync($"/api/quiz/attempts/{attemptId}/answers",
            new { questionSlug = "p0-m1-q9", text = "answer one" });
        var f1 = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(f1.GetProperty("graded").GetBoolean());

        // Budget spent — second freetext answer is stored but ungraded
        var second = await client.PostAsJsonAsync($"/api/quiz/attempts/{attemptId}/answers",
            new { questionSlug = "p0-m1-q10", text = "answer two" });
        var f2 = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(f2.GetProperty("graded").GetBoolean());
    }
}
