using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AgentAcademy.Api.Endpoints;

public static class CurriculumEndpoints
{
    public static void MapCurriculum(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/curriculum", async (HttpContext ctx, AppDbContext db) =>
        {
            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);
            var completed = await db.LessonProgress
                .Where(p => p.ProfileId == profileId)
                .Select(p => p.LessonSlug)
                .ToHashSetAsync();

            // Best score per quiz for this profile (finished attempts only)
            var bestScores = await db.QuizAttempts
                .Where(a => a.ProfileId == profileId && a.Score != null)
                .GroupBy(a => a.QuizSlug)
                .Select(g => new { QuizSlug = g.Key, Best = g.Max(a => a.Score) })
                .ToDictionaryAsync(x => x.QuizSlug, x => x.Best);

            var phases = await db.Phases
                .OrderBy(p => p.Order)
                .Include(p => p.Modules.OrderBy(m => m.Order))
                .ThenInclude(m => m.Lessons.OrderBy(l => l.Order))
                .Include(p => p.Modules)
                .ThenInclude(m => m.Quiz)
                .AsSplitQuery()
                .ToListAsync();

            var result = phases.Select(p =>
            {
                var lessonSlugs = p.Modules.SelectMany(m => m.Lessons).Select(l => l.Slug).ToList();
                var done = lessonSlugs.Count(completed.Contains);
                return new
                {
                    p.Slug,
                    p.Title,
                    p.Description,
                    LessonCount = lessonSlugs.Count,
                    CompletedCount = done,
                    Modules = p.Modules.Select(m => new
                    {
                        m.Slug,
                        m.Title,
                        m.Description,
                        QuizSlug = m.Quiz?.Slug,
                        BestScore = m.Quiz != null && bestScores.TryGetValue(m.Quiz.Slug, out var s) ? s : null,
                        Lessons = m.Lessons.Select(l => new
                        {
                            l.Slug,
                            l.Title,
                            l.Minutes,
                            Completed = completed.Contains(l.Slug),
                        }),
                    }),
                };
            });

            return Results.Ok(result);
        });
    }
}
