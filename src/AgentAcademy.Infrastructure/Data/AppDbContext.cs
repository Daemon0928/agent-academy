using AgentAcademy.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentAcademy.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Phase> Phases => Set<Phase>();
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<LessonProgress> LessonProgress => Set<LessonProgress>();
    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
    public DbSet<AnswerRecord> AnswerRecords => Set<AnswerRecord>();
    public DbSet<TutorMessage> TutorMessages => Set<TutorMessage>();
    public DbSet<AiUsage> AiUsage => Set<AiUsage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Phase>().HasIndex(p => p.Slug).IsUnique();
        b.Entity<Module>().HasIndex(m => m.Slug).IsUnique();
        b.Entity<Lesson>().HasIndex(l => l.Slug).IsUnique();
        b.Entity<Quiz>().HasIndex(q => q.Slug).IsUnique();
        b.Entity<Question>().HasIndex(q => q.Slug).IsUnique();

        b.Entity<Module>()
            .HasOne(m => m.Quiz)
            .WithOne(q => q!.Module!)
            .HasForeignKey<Quiz>(q => q.ModuleId);

        b.Entity<LessonProgress>()
            .HasIndex(p => new { p.ProfileId, p.LessonSlug })
            .IsUnique();

        b.Entity<AiUsage>()
            .HasIndex(u => new { u.ProfileId, u.Day })
            .IsUnique();

        b.Entity<TutorMessage>()
            .HasIndex(t => new { t.ProfileId, t.LessonSlug });
    }
}
