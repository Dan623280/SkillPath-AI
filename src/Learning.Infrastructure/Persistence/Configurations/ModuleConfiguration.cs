using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Learning.Domain.Entities;

namespace Learning.Infrastructure.Persistence.Configurations;

public sealed class ModuleConfiguration : IEntityTypeConfiguration<Module>
{
    public void Configure(EntityTypeBuilder<Module> builder)
    {
        builder.ToTable("modules", LearningDbContext.SchemaName);

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(x => x.CourseId)
            .HasColumnName("course_id")
            .IsRequired();

        builder.Property(x => x.Title)
            .HasColumnName("title")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasColumnName("description")
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.OrderIndex)
            .HasColumnName("order_index")
            .IsRequired();

        builder.OwnsOne(x => x.Methodology, methodology =>
        {
            methodology.Property(m => m.LearningObjective)
                .HasColumnName("learning_objective")
                .HasMaxLength(1000)
                .IsRequired();

            methodology.Property(m => m.TheorySummary)
                .HasColumnName("theory_summary")
                .HasMaxLength(4000)
                .IsRequired();

            methodology.Property(m => m.DoubtsGuidance)
                .HasColumnName("doubts_guidance")
                .HasMaxLength(2000)
                .IsRequired();

            methodology.Property(m => m.SelfExplanationPrompt)
                .HasColumnName("self_explanation_prompt")
                .HasMaxLength(2000)
                .IsRequired();

            methodology.Property(m => m.ChallengeStatement)
                .HasColumnName("challenge_statement")
                .HasMaxLength(3000)
                .IsRequired();

            methodology.Property(m => m.EvaluationRubric)
                .HasColumnName("evaluation_rubric")
                .HasMaxLength(3000)
                .IsRequired();

            methodology.Property(m => m.FeedbackGuidelines)
                .HasColumnName("feedback_guidelines")
                .HasMaxLength(2000)
                .IsRequired();

            methodology.Property(m => m.AdvancementCriteria)
                .HasColumnName("advancement_criteria")
                .HasMaxLength(1000)
                .IsRequired();
        });

        builder.Navigation(x => x.Methodology).IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasIndex(x => new { x.CourseId, x.OrderIndex })
            .HasDatabaseName("ux_modules_course_id_order_index")
            .IsUnique();

        builder.HasOne(x => x.Course)
            .WithMany(c => c.Modules)
            .HasForeignKey(x => x.CourseId)
            .HasConstraintName("fk_modules_course_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Lessons).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
