using Billing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.Infrastructure.Persistence.Configurations;

public class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> builder)
    {
        builder.ToTable("subscriptions");

        builder.HasKey(subscription => subscription.Id);

        builder.Property(subscription => subscription.Id)
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(subscription => subscription.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(subscription => subscription.UserId)
            .IsRequired();

        builder.Property(subscription => subscription.PlanId)
            .IsRequired();

        builder.Property(subscription => subscription.Status)
            .IsRequired();

        builder.Property(subscription => subscription.StartDate)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(subscription => subscription.EndDate)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(subscription => subscription.CancelledAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired(false);

        builder.HasIndex(subscription => subscription.UserId);

        builder.HasOne<Plan>()
            .WithMany()
            .HasForeignKey(subscription => subscription.PlanId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}