using Billing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Billing.Infrastructure.Persistence.Configurations;

public class PaymentAttemptConfiguration : IEntityTypeConfiguration<PaymentAttempt>
{
    public void Configure(EntityTypeBuilder<PaymentAttempt> builder)
    {
        builder.ToTable("payment_attempts");

        builder.HasKey(payment => payment.Id);

        builder.Property(payment => payment.Id)
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(payment => payment.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(payment => payment.UserId)
            .IsRequired();

        builder.Property(payment => payment.PlanId)
            .IsRequired();

        builder.Property(payment => payment.Amount)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(payment => payment.Status)
            .IsRequired();

        builder.Property(payment => payment.ProcessedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired(false);

        builder.Property(payment => payment.FailureReason)
            .HasMaxLength(500)
            .IsRequired(false);

        builder.HasIndex(payment => payment.UserId);

        builder.HasOne<Plan>()
            .WithMany()
            .HasForeignKey(payment => payment.PlanId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}