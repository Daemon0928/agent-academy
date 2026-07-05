using System.Text.Json;
using AgentAcademy.Core.Entities;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AgentAcademy.Api.Endpoints;

public static class LessonEndpoints
{
    public static void MapLessons(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/lessons/{slug}", async (string slug, HttpContext ctx, AppDbContext db) =>
        {
            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);

            var lesson = await db.Lessons
                .Include(l => l.Module!)
                .ThenInclude(m => m.Phase)
                .FirstOrDefaultAsync(l => l.Slug == slug);
            if (lesson is null) return Results.NotFound();

            // Flat ordered list of all lessons for prev/next navigation
            var ordered = await db.Lessons
                .Include(l => l.Module!)
                .ThenInclude(m => m.Phase)
                .OrderBy(l => l.Module!.Phase!.Order)
                .ThenBy(l => l.Module!.Order)
                .ThenBy(l => l.Order)
                .Select(l => new { l.Slug, l.Title })
                .ToListAsync();

            var index = ordered.FindIndex(l => l.Slug == slug);
            var completed = await db.LessonProgress
                .AnyAsync(p => p.ProfileId == profileId && p.LessonSlug == slug);

            return Results.Ok(new
            {
                lesson.Slug,
                lesson.Title,
                lesson.Minutes,
                Objectives = JsonSerializer.Deserialize<List<string>>(lesson.ObjectivesJson) ?? [],
                lesson.MarkdownBody,
                Module = new { lesson.Module!.Slug, lesson.Module.Title },
                Phase = new { lesson.Module.Phase!.Slug, lesson.Module.Phase.Title },
                Prev = index > 0 ? ordered[index - 1] : null,
                Next = index >= 0 && index < ordered.Count - 1 ? ordered[index + 1] : null,
                Completed = completed,
            });
        });

        app.MapPost("/api/lessons/{slug}/complete", async (string slug, HttpContext ctx, AppDbContext db) =>
        {
            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);

            if (!await db.Lessons.AnyAsync(l => l.Slug == slug))
                return Results.NotFound();

            var exists = await db.LessonProgress
                .AnyAsync(p => p.ProfileId == profileId && p.LessonSlug == slug);
            if (!exists)
            {
                db.LessonProgress.Add(new LessonProgress
                {
                    ProfileId = profileId,
                    LessonSlug = slug,
                    CompletedAt = DateTime.UtcNow,
                });
                await db.SaveChangesAsync();
            }

            return Results.Ok(new { slug, completed = true });
        });
    }
}
