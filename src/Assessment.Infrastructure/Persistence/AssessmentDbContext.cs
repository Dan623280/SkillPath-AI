using Assessment.Domain.Entities;
using Assessment.Domain.Enums;
using Assessment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Assessment.Infrastructure.Persistence;

/// <summary>
/// DbContext propio del microservicio. Todas las tablas viven en el esquema <c>assessment</c>
/// (incluido <c>__EFMigrationsHistory</c>) y no existen FKs hacia otros esquemas.
/// </summary>
public class AssessmentDbContext(DbContextOptions<AssessmentDbContext> options) : DbContext(options), IUnitOfWork
{
    public const string SchemaName = "assessment";

    public DbSet<Evaluation> Evaluations => Set<Evaluation>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<Attempt> Attempts => Set<Attempt>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();
    public DbSet<Challenge> Challenges => Set<Challenge>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<UnderstandingCheck> UnderstandingChecks => Set<UnderstandingCheck>();
    public DbSet<UnderstandingCheckResponse> UnderstandingCheckResponses => Set<UnderstandingCheckResponse>();
    public DbSet<FeedbackEntry> FeedbackEntries => Set<FeedbackEntry>();
    public DbSet<LessonProgress> LessonProgress => Set<LessonProgress>();
    public DbSet<ModuleCompletionRule> ModuleCompletionRules => Set<ModuleCompletionRule>();
    public DbSet<ModuleCompletion> ModuleCompletions => Set<ModuleCompletion>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(SchemaName);

        // Los Guid se generan en el backend (ValueGeneratedNever en cada entidad): evita que EF
        // trate hijos nuevos con Id ya asignado como entidades existentes.

        b.Entity<Evaluation>(e =>
        {
            e.ToTable("evaluations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.Topic).HasMaxLength(200);
            e.Property(x => x.PassingScore).HasPrecision(5, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.Property(x => x.UpdatedAt).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.CourseId, x.Status });
            e.HasIndex(x => x.ModuleId);
            e.HasIndex(x => x.LessonId);
            e.HasMany(x => x.Questions).WithOne().HasForeignKey(q => q.EvaluationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Question>(e =>
        {
            e.ToTable("questions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Text).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Topic).HasMaxLength(200);
            e.Property(x => x.Points).HasPrecision(8, 2);
            e.HasIndex(x => x.EvaluationId);
            e.HasMany(x => x.Options).WithOne().HasForeignKey(o => o.QuestionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<QuestionOption>(e =>
        {
            e.ToTable("question_options");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Text).HasMaxLength(1000).IsRequired();
            e.HasIndex(x => x.QuestionId);
        });

        b.Entity<Attempt>(e =>
        {
            e.ToTable("attempts");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.StartedAt).HasColumnType("timestamptz");
            e.Property(x => x.SubmittedAt).HasColumnType("timestamptz");
            e.Property(x => x.Score).HasPrecision(5, 2);
            e.Property(x => x.EarnedPoints).HasPrecision(10, 2);
            e.Property(x => x.TotalPoints).HasPrecision(10, 2);
            e.HasIndex(x => new { x.UserId, x.EvaluationId });
            e.HasIndex(x => new { x.EvaluationId, x.UserId, x.AttemptNumber }).IsUnique();
            e.HasOne(x => x.Evaluation).WithMany().HasForeignKey(x => x.EvaluationId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Answers).WithOne().HasForeignKey(a => a.AttemptId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AttemptAnswer>(e =>
        {
            e.ToTable("attempt_answers");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.PointsAwarded).HasPrecision(8, 2);
            e.HasIndex(x => new { x.AttemptId, x.QuestionId }).IsUnique();
            e.HasOne<Question>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Challenge>(e =>
        {
            e.ToTable("challenges");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.Instructions).IsRequired();
            e.Property(x => x.PassingScore).HasPrecision(5, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.Property(x => x.UpdatedAt).HasColumnType("timestamptz");
            e.OwnsMany(x => x.EvaluationCriteria, o => o.ToJson());
            e.HasIndex(x => new { x.CourseId, x.Status });
        });

        b.Entity<Submission>(e =>
        {
            e.ToTable("submissions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Url).HasMaxLength(2000);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.SubmittedAt).HasColumnType("timestamptz");
            e.Property(x => x.EvaluatedAt).HasColumnType("timestamptz");
            e.Property(x => x.Score).HasPrecision(5, 2);
            e.OwnsMany(x => x.CriteriaScores, o => o.ToJson());
            e.HasIndex(x => new { x.UserId, x.ChallengeId });
            e.HasOne(x => x.Challenge).WithMany().HasForeignKey(x => x.ChallengeId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<UnderstandingCheck>(e =>
        {
            e.ToTable("understanding_checks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.HasIndex(x => x.CourseId);
        });

        b.Entity<UnderstandingCheckResponse>(e =>
        {
            e.ToTable("understanding_check_responses");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.SubmittedAt).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.UserId, x.UnderstandingCheckId });
            e.HasOne<UnderstandingCheck>().WithMany().HasForeignKey(x => x.UnderstandingCheckId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<FeedbackEntry>(e =>
        {
            e.ToTable("feedback_entries");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.HasIndex(x => x.AttemptId);
            e.HasIndex(x => x.SubmissionId);
            e.HasIndex(x => x.UnderstandingCheckId);
            e.HasIndex(x => x.UserId);
        });

        b.Entity<LessonProgress>(e =>
        {
            e.ToTable("lesson_progress");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.CompletedAt).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.UserId, x.LessonId }).IsUnique();
            e.HasIndex(x => new { x.UserId, x.CourseId });
        });

        b.Entity<ModuleCompletionRule>(e =>
        {
            e.ToTable("module_completion_rules");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.MinimumScore).HasPrecision(5, 2);
            e.Property(x => x.UpdatedAt).HasColumnType("timestamptz");
            e.HasIndex(x => x.ModuleId).IsUnique();
            e.HasIndex(x => x.CourseId);
        });

        b.Entity<ModuleCompletion>(e =>
        {
            e.ToTable("module_completions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.CompletedAt).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.UserId, x.ModuleId }).IsUnique();
        });
    }
}
