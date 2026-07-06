using System.Threading.RateLimiting;
using AgentAcademy.Api.Endpoints;
using AgentAcademy.Infrastructure.Ai;
using AgentAcademy.Infrastructure.Content;
using AgentAcademy.Infrastructure.Data;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

var dbPath = builder.Configuration["Database:Path"] ?? "agentacademy.db";
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddScoped<ContentLoader>();
builder.Services.AddAgentAcademyAi(builder.Configuration);

// Resolve the content directory once and share it (startup sync + admin reload)
var contentPath = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Content:Path"] ?? "content"));
builder.Services.AddSingleton(new ContentLocation(contentPath));

// Global abuse protection for the public demo: per-IP fixed window. This is the coarse
// outer gate; the fine-grained per-profile daily AI budget lives in AiUsageService.
// Disabled by default in Development/tests (see appsettings.Development.json).
var rateLimitingEnabled = builder.Configuration.GetValue("RateLimit:Enabled", true);
if (rateLimitingEnabled)
{
    var permitPerMinute = builder.Configuration.GetValue("RateLimit:PermitLimitPerMinute", 120);
    builder.Services.AddRateLimiter(o =>
    {
        o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
    });
}

const string devCors = "DevClient";
builder.Services.AddCors(o => o.AddPolicy(devCors, p => p
    .WithOrigins("http://localhost:5173")
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

app.UseCors(devCors);
if (rateLimitingEnabled) app.UseRateLimiter();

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
app.MapTutor();
app.MapAuth();
app.MapAdmin();

// Serve the built React client (wwwroot) in the Docker image / production
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html").ShortCircuit();

app.Run();

// Exposed for WebApplicationFactory in integration tests
public partial class Program;
