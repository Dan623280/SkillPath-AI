using Learning.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Learning.Infrastructure.Persistence.Configurations;

public sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courses", LearningDbContext.SchemaName);

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(x => x.CategoryId)
            .HasColumnName("category_id")
            .IsRequired();

        builder.Property(x => x.TeacherId)
            .HasColumnName("teacher_id")
            .IsRequired();

        builder.Property(x => x.Title)
            .HasColumnName("title")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Slug)
            .HasColumnName("slug")
            .HasMaxLength(140)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasColumnName("description")
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.Level)
            .HasColumnName("level")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Requirements)
            .HasColumnName("requirements")
            .HasMaxLength(Course.MaxRequirementsLength);

        builder.Property(x => x.Icon)
            .HasColumnName("icon")
            .HasMaxLength(50);

        builder.Property(x => x.AccessTier)
            .HasColumnName("access_tier")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.IsIndexedInCatalog)
            .HasColumnName("is_indexed_in_catalog")
            .IsRequired();

        builder.Property(x => x.CatalogIndexedAt)
            .HasColumnName("catalog_indexed_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.PublishedAt)
            .HasColumnName("published_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.PublishedByAdminId)
            .HasColumnName("published_by_admin_id");

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasIndex(x => x.Slug)
            .HasDatabaseName("ux_courses_slug")
            .IsUnique();

        builder.HasIndex(x => x.CategoryId)
            .HasDatabaseName("ix_courses_category_id");

        builder.HasIndex(x => x.TeacherId)
            .HasDatabaseName("ix_courses_teacher_id");

        builder.HasIndex(x => new { x.Status, x.IsIndexedInCatalog })
            .HasDatabaseName("ix_courses_status_catalog_indexed");

        builder.HasIndex(x => new { x.AccessTier, x.Status })
            .HasDatabaseName("ix_courses_access_tier_status");

        builder.HasOne(x => x.Category)
            .WithMany(c => c.Courses)
            .HasForeignKey(x => x.CategoryId)
            .HasConstraintName("fk_courses_category_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(x => x.Modules).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Enrollments).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(x => x.DomainEvents);
    }
}
