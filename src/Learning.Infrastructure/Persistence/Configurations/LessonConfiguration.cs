using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Learning.Domain.Entities;

namespace Learning.Infrastructure.Persistence.Configurations;

public sealed class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.ToTable("lessons", LearningDbContext.SchemaName);

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(x => x.ModuleId)
            .HasColumnName("module_id")
            .IsRequired();

        builder.Property(x => x.Title)
            .HasColumnName("title")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.LearningObjective)
            .HasColumnName("learning_objective")
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(x => x.TheoryContent)
            .HasColumnName("theory_content")
            .HasMaxLength(20000)
            .IsRequired();

        builder.Property(x => x.CodeExample)
            .HasColumnName("code_example")
            .HasMaxLength(10000);

        builder.Property(x => x.CodeLanguage)
            .HasColumnName("code_language")
            .HasMaxLength(40);

        builder.Property(x => x.EstimatedMinutes)
            .HasColumnName("estimated_minutes")
            .IsRequired();

        builder.Property(x => x.OrderIndex)
            .HasColumnName("order_index")
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasIndex(x => new { x.ModuleId, x.OrderIndex })
            .HasDatabaseName("ux_lessons_module_id_order_index")
            .IsUnique();

        builder.HasOne(x => x.Module)
            .WithMany(m => m.Lessons)
            .HasForeignKey(x => x.ModuleId)
            .HasConstraintName("fk_lessons_module_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Resources).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
