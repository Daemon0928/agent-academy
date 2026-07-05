using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AgentAcademy.Tests;

/// <summary>
/// Integration tests running against the real /content directory,
/// so they also validate that all committed content parses.
/// </summary>
public class ApiSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiSmokeTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(b =>
            b.UseSetting("Database:Path", Path.Combine(Path.GetTempPath(), $"aa-test-{Guid.NewGuid():N}.db")));
    }

    [Fact]
    public async Task Health_returns_ok()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Curriculum_contains_phase0_with_lessons()
    {
        var client = _factory.CreateClient();
        var phases = await client.GetFromJsonAsync<List<PhaseDto>>("/api/curriculum");

        Assert.NotNull(phases);
        var phase0 = Assert.Single(phases, p => p.Slug == "phase-0");
        var module = Assert.Single(phase0.Modules, m => m.Slug == "p0-m1-tokens");
        Assert.True(module.Lessons.Count >= 3);
        Assert.Equal("p0-m1-quiz", module.QuizSlug);
    }

    [Fact]
    public async Task Lesson_detail_has_body_objectives_and_navigation()
    {
        var client = _factory.CreateClient();
        var lesson = await client.GetFromJsonAsync<LessonDto>("/api/lessons/p0-m1-l2");

        Assert.NotNull(lesson);
        Assert.Contains("context window", lesson.MarkdownBody, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(lesson.Objectives);
        Assert.Equal("p0-m1-l1", lesson.Prev?.Slug);
        Assert.Equal("p0-m1-l3", lesson.Next?.Slug);
    }

    [Fact]
    public async Task Completing_a_lesson_persists_for_the_profile_cookie()
    {
        var client = _factory.CreateClient(); // cookie container is per-client

        var before = await client.GetFromJsonAsync<LessonDto>("/api/lessons/p0-m1-l1");
        Assert.False(before!.Completed);

        var post = await client.PostAsync("/api/lessons/p0-m1-l1/complete", null);
        Assert.Equal(HttpStatusCode.OK, post.StatusCode);

        var after = await client.GetFromJsonAsync<LessonDto>("/api/lessons/p0-m1-l1");
        Assert.True(after!.Completed);

        var phases = await client.GetFromJsonAsync<List<PhaseDto>>("/api/curriculum");
        Assert.Equal(1, phases!.Single(p => p.Slug == "phase-0").CompletedCount);
    }

    [Fact]
    public async Task Unknown_lesson_returns_404()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/lessons/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private sealed record PhaseDto(string Slug, string Title, int LessonCount, int CompletedCount, List<ModuleDto> Modules);
    private sealed record ModuleDto(string Slug, string Title, string? QuizSlug, List<LessonSummaryDto> Lessons);
    private sealed record LessonSummaryDto(string Slug, string Title, int Minutes, bool Completed);
    private sealed record LessonRefDto(string Slug, string Title);
    private sealed record LessonDto(
        string Slug, string Title, int Minutes, List<string> Objectives, string MarkdownBody,
        LessonRefDto? Prev, LessonRefDto? Next, bool Completed);
}
