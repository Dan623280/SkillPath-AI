using Billing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.Infrastructure.Persistence.Configurations;

public class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("plans");

        builder.HasKey(plan => plan.Id);

        builder.Property(plan => plan.Id)
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(plan => plan.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(plan => plan.Type)
            .IsRequired();

        builder.Property(plan => plan.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(plan => plan.Description)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(plan => plan.Price)
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        builder.Property(plan => plan.DurationInDays)
            .IsRequired();

        builder.Property(plan => plan.IsActive)
            .IsRequired();

        builder.HasIndex(plan => plan.Type);
    }
}