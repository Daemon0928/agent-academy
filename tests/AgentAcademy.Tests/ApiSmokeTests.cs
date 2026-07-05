using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AgentAcademy.Tests;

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
    public async Task Curriculum_returns_seeded_phase_with_lessons()
    {
        var client = _factory.CreateClient();
        var phases = await client.GetFromJsonAsync<List<PhaseDto>>("/api/curriculum");

        Assert.NotNull(phases);
        var phase = Assert.Single(phases);
        Assert.Equal("phase-0", phase.Slug);
        var module = Assert.Single(phase.Modules);
        Assert.Equal(2, module.Lessons.Count);
    }

    private sealed record PhaseDto(string Slug, string Title, string Description, List<ModuleDto> Modules);
    private sealed record ModuleDto(string Slug, string Title, List<LessonDto> Lessons);
    private sealed record LessonDto(string Slug, string Title, int Minutes);
}
