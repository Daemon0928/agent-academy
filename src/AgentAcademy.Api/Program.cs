using AgentAcademy.Api.Endpoints;
using AgentAcademy.Core.Services;
using AgentAcademy.Infrastructure.Content;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

var dbPath = builder.Configuration["Database:Path"] ?? "agentacademy.db";
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddScoped<ContentLoader>();
builder.Services.AddSingleton<IAnswerGrader, NullAnswerGrader>(); // replaced by LLM grader in M3

const string devCors = "DevClient";
builder.Services.AddCors(o => o.AddPolicy(devCors, p => p
    .WithOrigins("http://localhost:5173")
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

app.UseCors(devCors);

// Resolve the content directory (markdown lessons, quizzes, diagrams)
var contentPath = Path.GetFullPath(
    Path.Combine(app.Environment.ContentRootPath, app.Configuration["Content:Path"] ?? "content"));

// Create schema and sync content from disk
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

    if (Directory.Exists(contentPath))
    {
        var loader = scope.ServiceProvider.GetRequiredService<ContentLoader>();
        await loader.SyncAsync(contentPath);
    }
    else
    {
        app.Logger.LogWarning("Content directory not found at {Path}; starting with empty curriculum", contentPath);
    }
}

// Serve lesson diagrams/images: /content/** maps to the content directory
if (Directory.Exists(contentPath))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(contentPath),
        RequestPath = "/content",
    });
}

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", time = DateTime.UtcNow }));
app.MapCurriculum();
app.MapLessons();
app.MapQuizzes();

// Serve the built React client (wwwroot) in the Docker image / production
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html").ShortCircuit();

app.Run();

// Exposed for WebApplicationFactory in integration tests
public partial class Program;
