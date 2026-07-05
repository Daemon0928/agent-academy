using AgentAcademy.Core.Entities;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var dbPath = builder.Configuration["Database:Path"] ?? "agentacademy.db";
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));

const string devCors = "DevClient";
builder.Services.AddCors(o => o.AddPolicy(devCors, p => p
    .WithOrigins("http://localhost:5173")
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

app.UseCors(devCors);

// Create schema + stub seed (replaced by ContentLoader in M1)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    if (!db.Phases.Any())
    {
        db.Phases.Add(new Phase
        {
            Slug = "phase-0",
            Title = "Phase 0 — LLM Fundamentals",
            Description = "Tokens, context, structured outputs, caching — the ground everything else stands on.",
            Order = 0,
            Modules =
            [
                new Module
                {
                    Slug = "p0-m1-tokens",
                    Title = "Tokens, context windows and cost",
                    Order = 1,
                    Lessons =
                    [
                        new Lesson { Slug = "p0-m1-l1", Title = "What is a token, really?", Order = 1, Minutes = 10,
                            MarkdownBody = "# What is a token, really?\n\n*Stub lesson — real content arrives with the M1 content pipeline.*" },
                        new Lesson { Slug = "p0-m1-l2", Title = "Context windows and why long context isn't free", Order = 2, Minutes = 12,
                            MarkdownBody = "# Context windows\n\n*Stub lesson — real content arrives with the M1 content pipeline.*" },
                    ],
                },
            ],
        });
        db.SaveChanges();
    }
}

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", time = DateTime.UtcNow }));

app.MapGet("/api/curriculum", async (AppDbContext db) =>
{
    var phases = await db.Phases
        .OrderBy(p => p.Order)
        .Select(p => new
        {
            p.Slug,
            p.Title,
            p.Description,
            Modules = p.Modules.OrderBy(m => m.Order).Select(m => new
            {
                m.Slug,
                m.Title,
                Lessons = m.Lessons.OrderBy(l => l.Order).Select(l => new
                {
                    l.Slug,
                    l.Title,
                    l.Minutes,
                }),
            }),
        })
        .ToListAsync();
    return Results.Ok(phases);
});

app.Run();

// Exposed for WebApplicationFactory in integration tests
public partial class Program;
