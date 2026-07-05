using System.Text.Json;
using AgentAcademy.Core.Entities;
using AgentAcademy.Infrastructure.Ai;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace AgentAcademy.Api.Endpoints;

public static class TutorEndpoints
{
    public record TutorRequest(string Message);

    private const int MaxHistoryMessages = 20;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapTutor(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/tutor/{lessonSlug}/history", async (string lessonSlug, HttpContext ctx, AppDbContext db, AiUsageService usage, IOptions<AiOptions> ai) =>
        {
            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);
            var messages = await db.TutorMessages
                .Where(t => t.ProfileId == profileId && t.LessonSlug == lessonSlug)
                .OrderBy(t => t.Id)
                .Select(t => new { Role = t.Role.ToString().ToLowerInvariant(), t.Content })
                .ToListAsync();
            var (tutorRemaining, _) = await usage.RemainingAsync(profileId);

            return Results.Ok(new
            {
                Enabled = ai.Value.Enabled,
                Messages = messages,
                Remaining = tutorRemaining == int.MaxValue ? (int?)null : tutorRemaining,
            });
        });

        app.MapPost("/api/tutor/{lessonSlug}", async (string lessonSlug, TutorRequest req, HttpContext ctx, AppDbContext db, AiUsageService usage, IOptions<AiOptions> ai) =>
        {
            var chat = ctx.RequestServices.GetService<IChatClient>();
            if (chat is null || !ai.Value.Enabled)
                return Results.Problem("AI tutor is not enabled on this server.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var message = (req.Message ?? "").Trim();
            if (message.Length is 0 or > 4000)
                return Results.BadRequest(new { error = "Message must be 1-4000 characters." });

            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);

            var lesson = await db.Lessons
                .Include(l => l.Module)
                .FirstOrDefaultAsync(l => l.Slug == lessonSlug);
            if (lesson is null) return Results.NotFound();

            if (!await usage.TryConsumeAsync(profileId, AiUsageKind.TutorMessage))
                return Results.Problem("Daily AI tutor budget reached — come back tomorrow!", statusCode: StatusCodes.Status429TooManyRequests);

            var history = await db.TutorMessages
                .Where(t => t.ProfileId == profileId && t.LessonSlug == lessonSlug)
                .OrderByDescending(t => t.Id)
                .Take(MaxHistoryMessages)
                .ToListAsync();
            history.Reverse();

            db.TutorMessages.Add(new TutorMessage
            {
                ProfileId = profileId,
                LessonSlug = lessonSlug,
                Role = TutorRole.User,
                Content = message,
                CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();

            var chatMessages = new List<ChatMessage>
            {
                new(ChatRole.System, BuildSystemPrompt(lesson)),
            };
            chatMessages.AddRange(history.Select(h =>
                new ChatMessage(h.Role == TutorRole.User ? ChatRole.User : ChatRole.Assistant, h.Content)));
            chatMessages.Add(new ChatMessage(ChatRole.User, message));

            // Stream the answer as SSE, accumulating for persistence
            ctx.Response.Headers.ContentType = "text/event-stream";
            ctx.Response.Headers.CacheControl = "no-cache";

            var full = new System.Text.StringBuilder();
            try
            {
                await foreach (var update in chat.GetStreamingResponseAsync(
                    chatMessages,
                    new ChatOptions { MaxOutputTokens = 1000 },
                    ctx.RequestAborted))
                {
                    if (string.IsNullOrEmpty(update.Text)) continue;
                    full.Append(update.Text);
                    await WriteSse(ctx, new { text = update.Text });
                }
            }
            catch (OperationCanceledException)
            {
                // client disconnected — persist what we have
            }
            catch (Exception ex)
            {
                await WriteSse(ctx, new { error = "The AI backend failed: " + ex.Message });
            }

            if (full.Length > 0)
            {
                db.TutorMessages.Add(new TutorMessage
                {
                    ProfileId = profileId,
                    LessonSlug = lessonSlug,
                    Role = TutorRole.Assistant,
                    Content = full.ToString(),
                    CreatedAt = DateTime.UtcNow,
                });
                await db.SaveChangesAsync();
            }

            if (!ctx.RequestAborted.IsCancellationRequested)
                await ctx.Response.WriteAsync("data: [DONE]\n\n");
            return Results.Empty;
        });
    }

    private static async Task WriteSse(HttpContext ctx, object payload)
    {
        await ctx.Response.WriteAsync($"data: {JsonSerializer.Serialize(payload, Json)}\n\n");
        await ctx.Response.Body.FlushAsync();
    }

    private static string BuildSystemPrompt(Lesson lesson)
    {
        // Cap the lesson body so a huge lesson can't blow the local model's context
        var body = lesson.MarkdownBody.Length > 12000 ? lesson.MarkdownBody[..12000] : lesson.MarkdownBody;
        return
            $"""
            You are the AgentAcademy tutor: a friendly, precise teaching assistant for a course
            on AI agentic development in .NET. The student is currently reading this lesson:

            LESSON: {lesson.Title} (module: {lesson.Module?.Title})
            ---
            {body}
            ---

            Rules:
            - Answer questions about this lesson and closely related fundamentals. Keep answers short
              (a few sentences unless asked for depth) and use C# for code examples.
            - Prefer guiding the student to the answer over dumping it; ask a check-in question when useful.
            - If asked about something unrelated to the course, politely steer back to the material.
            - Never invent facts about pricing or model specifics beyond what the lesson states.
            """;
    }
}
