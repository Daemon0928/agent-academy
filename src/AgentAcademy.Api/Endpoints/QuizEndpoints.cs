using System.Text.Json;
using AgentAcademy.Core.Entities;
using AgentAcademy.Core.Services;
using AgentAcademy.Infrastructure.Ai;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AgentAcademy.Api.Endpoints;

public static class QuizEndpoints
{
    public record AnswerRequest(string QuestionSlug, List<int>? Selected, string? Text);

    public static void MapQuizzes(this IEndpointRouteBuilder app)
    {
        // Questions for a module's quiz — without correct answers
        app.MapGet("/api/modules/{moduleSlug}/quiz", async (string moduleSlug, AppDbContext db) =>
        {
            var quiz = await db.Quizzes
                .Include(q => q.Module)
                .Include(q => q.Questions.OrderBy(x => x.Order))
                .FirstOrDefaultAsync(q => q.Module!.Slug == moduleSlug);
            if (quiz is null) return Results.NotFound();

            return Results.Ok(new
            {
                quiz.Slug,
                Module = new { quiz.Module!.Slug, quiz.Module.Title },
                Questions = quiz.Questions.Select(q => new
                {
                    q.Slug,
                    Type = q.Type.ToString().ToLowerInvariant(),
                    q.Prompt,
                    Options = JsonSerializer.Deserialize<List<string>>(q.OptionsJson) ?? [],
                    q.Difficulty,
                }),
            });
        });

        // Start an attempt
        app.MapPost("/api/quiz/{quizSlug}/attempts", async (string quizSlug, HttpContext ctx, AppDbContext db) =>
        {
            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);
            if (!await db.Quizzes.AnyAsync(q => q.Slug == quizSlug))
                return Results.NotFound();

            var attempt = new QuizAttempt
            {
                ProfileId = profileId,
                QuizSlug = quizSlug,
                StartedAt = DateTime.UtcNow,
            };
            db.QuizAttempts.Add(attempt);
            await db.SaveChangesAsync();
            return Results.Ok(new { attemptId = attempt.Id });
        });

        // Submit one answer — returns immediate feedback
        app.MapPost("/api/quiz/attempts/{attemptId:int}/answers",
            async (int attemptId, AnswerRequest req, HttpContext ctx, AppDbContext db, IAnswerGrader grader,
                AiUsageService usage, IOptions<AiOptions> ai) =>
        {
            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);
            var attempt = await db.QuizAttempts
                .FirstOrDefaultAsync(a => a.Id == attemptId && a.ProfileId == profileId);
            if (attempt is null) return Results.NotFound();
            if (attempt.FinishedAt is not null) return Results.BadRequest(new { error = "Attempt already finished." });

            var question = await db.Questions.FirstOrDefaultAsync(q => q.Slug == req.QuestionSlug);
            if (question is null) return Results.NotFound();

            if (await db.AnswerRecords.AnyAsync(a => a.QuizAttemptId == attemptId && a.QuestionSlug == req.QuestionSlug))
                return Results.BadRequest(new { error = "Question already answered in this attempt." });

            bool graded;
            bool correct;
            string? feedback = null;

            if (question.Type == QuestionType.FreeText)
            {
                var text = (req.Text ?? "").Trim();
                if (text.Length == 0) return Results.BadRequest(new { error = "Empty answer." });

                // Only spend an LLM call if AI is enabled and the profile has grading budget left
                var result = ai.Value.Enabled && await usage.TryConsumeAsync(profileId, AiUsageKind.Grading)
                    ? await grader.GradeAsync(question.Prompt, AnswerChecker.ModelAnswer(question), text)
                    : null;
                graded = result is not null;
                correct = result?.Correct ?? false;
                feedback = result?.Feedback;
            }
            else
            {
                if (req.Selected is null || req.Selected.Count == 0)
                    return Results.BadRequest(new { error = "No option selected." });
                graded = true;
                correct = AnswerChecker.CheckChoice(question, req.Selected);
            }

            db.AnswerRecords.Add(new AnswerRecord
            {
                QuizAttemptId = attemptId,
                QuestionSlug = question.Slug,
                GivenJson = question.Type == QuestionType.FreeText
                    ? JsonSerializer.Serialize(req.Text)
                    : JsonSerializer.Serialize(req.Selected),
                Correct = correct,
                AiFeedback = feedback,
                AnsweredAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                graded,
                correct = graded ? correct : (bool?)null,
                feedback,
                question.Explanation,
                CorrectOptions = question.Type == QuestionType.FreeText ? null : AnswerChecker.CorrectIndices(question),
                ModelAnswer = question.Type == QuestionType.FreeText ? AnswerChecker.ModelAnswer(question) : null,
            });
        });

        // Finish the attempt — score over graded questions only
        app.MapPost("/api/quiz/attempts/{attemptId:int}/finish", async (int attemptId, HttpContext ctx, AppDbContext db) =>
        {
            var profileId = await ProfileHttp.GetOrCreateProfileAsync(ctx, db);
            var attempt = await db.QuizAttempts
                .Include(a => a.Answers)
                .FirstOrDefaultAsync(a => a.Id == attemptId && a.ProfileId == profileId);
            if (attempt is null) return Results.NotFound();

            var questionSlugs = attempt.Answers.Select(a => a.QuestionSlug).ToList();
            var freetextSlugs = await db.Questions
                .Where(q => questionSlugs.Contains(q.Slug) && q.Type == QuestionType.FreeText)
                .Select(q => q.Slug)
                .ToListAsync();

            // Graded = every MCQ + freetext answers that received AI feedback
            var graded = attempt.Answers
                .Where(a => !freetextSlugs.Contains(a.QuestionSlug) || a.AiFeedback is not null)
                .ToList();

            attempt.FinishedAt = DateTime.UtcNow;
            attempt.Score = graded.Count == 0 ? 0 : (int)Math.Round(100.0 * graded.Count(a => a.Correct) / graded.Count);
            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                attempt.Score,
                Total = attempt.Answers.Count,
                Graded = graded.Count,
                CorrectCount = graded.Count(a => a.Correct),
            });
        });
    }
}
