namespace AgentAcademy.Core.Entities;

/// <summary>A top-level roadmap phase (e.g. "Phase 1 — The agent loop in C#").</summary>
public class Phase
{
    public int Id { get; set; }
    public required string Slug { get; set; }
    public required string Title { get; set; }
    public string Description { get; set; } = "";
    public int Order { get; set; }
    public List<Module> Modules { get; set; } = [];
}

public class Module
{
    public int Id { get; set; }
    public required string Slug { get; set; }
    public required string Title { get; set; }
    public string Description { get; set; } = "";
    public int Order { get; set; }
    public int PhaseId { get; set; }
    public Phase? Phase { get; set; }
    public List<Lesson> Lessons { get; set; } = [];
    public Quiz? Quiz { get; set; }
}

public class Lesson
{
    public int Id { get; set; }
    public required string Slug { get; set; }
    public required string Title { get; set; }
    public int Order { get; set; }
    public int Minutes { get; set; }
    /// <summary>Learning objectives, stored as JSON array of strings.</summary>
    public string ObjectivesJson { get; set; } = "[]";
    public string MarkdownBody { get; set; } = "";
    public int ModuleId { get; set; }
    public Module? Module { get; set; }
}

public class Quiz
{
    public int Id { get; set; }
    public required string Slug { get; set; }
    public int ModuleId { get; set; }
    public Module? Module { get; set; }
    public List<Question> Questions { get; set; } = [];
}

public enum QuestionType { Single, Multi, FreeText }

public class Question
{
    public int Id { get; set; }
    /// <summary>Stable identifier so attempts survive content reloads.</summary>
    public required string Slug { get; set; }
    public QuestionType Type { get; set; }
    public required string Prompt { get; set; }
    /// <summary>JSON array of option strings (empty for freetext).</summary>
    public string OptionsJson { get; set; } = "[]";
    /// <summary>JSON array of correct option indices, or model answer text for freetext.</summary>
    public string CorrectJson { get; set; } = "[]";
    public string Explanation { get; set; } = "";
    public int Difficulty { get; set; } = 1;
    public int Order { get; set; }
    public int QuizId { get; set; }
    public Quiz? Quiz { get; set; }
}
