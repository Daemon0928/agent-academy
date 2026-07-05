using System.Text.Json;
using AgentAcademy.Core.Entities;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace AgentAcademy.Infrastructure.Content;

public record ContentSyncResult(int Phases, int Modules, int Lessons, int Quizzes, int Questions);

/// <summary>
/// Syncs the /content directory (markdown + yaml + quiz.json, committed to git)
/// into the content tables of the database. Content tables are wiped and re-seeded;
/// user tables (progress, attempts) are keyed by slug and untouched.
/// </summary>
public class ContentLoader(AppDbContext db, ILogger<ContentLoader> log)
{
    private static readonly IDeserializer Yaml = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ContentSyncResult> SyncAsync(string rootPath, CancellationToken ct = default)
    {
        if (!Directory.Exists(rootPath))
            throw new DirectoryNotFoundException($"Content root not found: {Path.GetFullPath(rootPath)}");

        var phases = LoadPhases(rootPath);

        await db.Questions.ExecuteDeleteAsync(ct);
        await db.Quizzes.ExecuteDeleteAsync(ct);
        await db.Lessons.ExecuteDeleteAsync(ct);
        await db.Modules.ExecuteDeleteAsync(ct);
        await db.Phases.ExecuteDeleteAsync(ct);

        db.Phases.AddRange(phases);
        await db.SaveChangesAsync(ct);

        var result = new ContentSyncResult(
            phases.Count,
            phases.Sum(p => p.Modules.Count),
            phases.Sum(p => p.Modules.Sum(m => m.Lessons.Count)),
            phases.Sum(p => p.Modules.Count(m => m.Quiz is not null)),
            phases.Sum(p => p.Modules.Sum(m => m.Quiz?.Questions.Count ?? 0)));

        log.LogInformation(
            "Content synced: {Phases} phases, {Modules} modules, {Lessons} lessons, {Questions} quiz questions",
            result.Phases, result.Modules, result.Lessons, result.Questions);
        return result;
    }

    private static List<Phase> LoadPhases(string rootPath)
    {
        var phases = new List<Phase>();
        foreach (var phaseDir in Directory.GetDirectories(rootPath).Order())
        {
            var metaPath = Path.Combine(phaseDir, "phase.yaml");
            if (!File.Exists(metaPath)) continue; // skip non-phase dirs

            var meta = Yaml.Deserialize<PhaseMeta>(File.ReadAllText(metaPath));
            var phase = new Phase
            {
                Slug = meta.Slug,
                Title = meta.Title,
                Description = meta.Description,
                Order = meta.Order,
                Modules = LoadModules(phaseDir),
            };
            phases.Add(phase);
        }
        return phases;
    }

    private static List<Module> LoadModules(string phaseDir)
    {
        var modules = new List<Module>();
        foreach (var moduleDir in Directory.GetDirectories(phaseDir).Order())
        {
            var metaPath = Path.Combine(moduleDir, "module.yaml");
            if (!File.Exists(metaPath)) continue;

            var meta = Yaml.Deserialize<ModuleMeta>(File.ReadAllText(metaPath));
            var module = new Module
            {
                Slug = meta.Slug,
                Title = meta.Title,
                Description = meta.Description,
                Order = meta.Order,
                Lessons = LoadLessons(moduleDir),
                Quiz = LoadQuiz(moduleDir),
            };
            modules.Add(module);
        }
        return modules;
    }

    private static List<Lesson> LoadLessons(string moduleDir)
    {
        var lessons = new List<Lesson>();
        foreach (var file in Directory.GetFiles(moduleDir, "lesson-*.md").Order())
        {
            var (meta, body) = Frontmatter.Parse<LessonFrontmatter>(File.ReadAllText(file));
            lessons.Add(new Lesson
            {
                Slug = meta.Slug,
                Title = meta.Title,
                Order = meta.Order,
                Minutes = meta.Minutes,
                ObjectivesJson = JsonSerializer.Serialize(meta.Objectives, Json),
                MarkdownBody = body,
            });
        }
        return lessons;
    }

    private static Quiz? LoadQuiz(string moduleDir)
    {
        var quizPath = Path.Combine(moduleDir, "quiz.json");
        if (!File.Exists(quizPath)) return null;

        var quizFile = JsonSerializer.Deserialize<QuizFile>(File.ReadAllText(quizPath), Json)
            ?? throw new FormatException($"quiz.json deserialized to null: {quizPath}");

        return new Quiz
        {
            Slug = quizFile.Slug,
            Questions = quizFile.Questions.Select((q, i) => new Question
            {
                Slug = q.Slug,
                Type = q.Type.ToLowerInvariant() switch
                {
                    "single" => QuestionType.Single,
                    "multi" => QuestionType.Multi,
                    "freetext" => QuestionType.FreeText,
                    _ => throw new FormatException($"Unknown question type '{q.Type}' in {quizPath}"),
                },
                Prompt = q.Prompt,
                OptionsJson = JsonSerializer.Serialize(q.Options, Json),
                CorrectJson = q.Type.Equals("freetext", StringComparison.OrdinalIgnoreCase)
                    ? JsonSerializer.Serialize(q.ModelAnswer ?? "", Json)
                    : JsonSerializer.Serialize(q.Correct, Json),
                Explanation = q.Explanation,
                Difficulty = q.Difficulty,
                Order = i + 1,
            }).ToList(),
        };
    }
}
