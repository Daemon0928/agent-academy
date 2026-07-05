namespace AgentAcademy.Infrastructure.Content;

/// <summary>Parsed from phase.yaml in each phase directory.</summary>
public class PhaseMeta
{
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int Order { get; set; }
}

/// <summary>Parsed from module.yaml in each module directory.</summary>
public class ModuleMeta
{
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int Order { get; set; }
}

/// <summary>Parsed from the YAML frontmatter block of a lesson .md file.</summary>
public class LessonFrontmatter
{
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public int Minutes { get; set; }
    public int Order { get; set; }
    public List<string> Objectives { get; set; } = [];
}

/// <summary>Parsed from quiz.json in a module directory.</summary>
public class QuizFile
{
    public string Slug { get; set; } = "";
    public List<QuestionFile> Questions { get; set; } = [];
}

public class QuestionFile
{
    public string Slug { get; set; } = "";
    /// <summary>"single" | "multi" | "freetext"</summary>
    public string Type { get; set; } = "single";
    public string Prompt { get; set; } = "";
    public List<string> Options { get; set; } = [];
    /// <summary>Correct option indices; empty for freetext.</summary>
    public List<int> Correct { get; set; } = [];
    /// <summary>Model answer for freetext questions.</summary>
    public string? ModelAnswer { get; set; }
    public string Explanation { get; set; } = "";
    public int Difficulty { get; set; } = 1;
}
