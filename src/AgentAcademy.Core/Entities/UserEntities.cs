namespace AgentAcademy.Core.Entities;

/// <summary>Anonymous browser profile minted via cookie on first visit. No registration.</summary>
public class Profile
{
    public Guid Id { get; set; }
    public string? DisplayName { get; set; }
    public bool IsOwner { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class LessonProgress
{
    public int Id { get; set; }
    public Guid ProfileId { get; set; }
    /// <summary>Keyed by slug (not FK) so progress survives content reloads.</summary>
    public required string LessonSlug { get; set; }
    public DateTime CompletedAt { get; set; }
}

public class QuizAttempt
{
    public int Id { get; set; }
    public Guid ProfileId { get; set; }
    public required string QuizSlug { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    /// <summary>Score in percent (0-100), set on finish.</summary>
    public int? Score { get; set; }
    public List<AnswerRecord> Answers { get; set; } = [];
}

public class AnswerRecord
{
    public int Id { get; set; }
    public int QuizAttemptId { get; set; }
    public QuizAttempt? QuizAttempt { get; set; }
    public required string QuestionSlug { get; set; }
    /// <summary>JSON array of chosen indices, or free text answer.</summary>
    public required string GivenJson { get; set; }
    public bool Correct { get; set; }
    /// <summary>AI feedback for freetext answers.</summary>
    public string? AiFeedback { get; set; }
    public DateTime AnsweredAt { get; set; }
}

public enum TutorRole { User, Assistant }

public class TutorMessage
{
    public int Id { get; set; }
    public Guid ProfileId { get; set; }
    public required string LessonSlug { get; set; }
    public TutorRole Role { get; set; }
    public required string Content { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Daily AI usage counter for demo-abuse protection.</summary>
public class AiUsage
{
    public int Id { get; set; }
    public Guid ProfileId { get; set; }
    public DateOnly Day { get; set; }
    public int TutorMessages { get; set; }
    public int Gradings { get; set; }
}
