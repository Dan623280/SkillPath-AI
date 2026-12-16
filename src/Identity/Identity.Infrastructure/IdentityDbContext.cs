using Microsoft.EntityFrameworkCore;
using SkillPath.Identity.Domain;

namespace SkillPath.Identity.Infrastructure;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<UserAudit> UserAudits => Set<UserAudit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => IdentityModel.Configure(modelBuilder);

    public static DbContextOptionsBuilder UseIdentityPostgres(DbContextOptionsBuilder builder, string connection)
        => builder.UseNpgsql(connection, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory", "identity"));
}

internal static class IdentityModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("identity");
        modelBuilder.Entity<User>(b =>
        {
            b.ToTable("users");
            b.HasKey(u => u.Id);
            b.Property(u => u.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(u => u.Email).HasColumnName("email").HasMaxLength(254).IsRequired();
            b.Property(u => u.NormalizedEmail).HasColumnName("normalized_email").HasMaxLength(254).IsRequired();
            b.HasIndex(u => u.NormalizedEmail).HasDatabaseName("ux_identity_users_normalized_email").IsUnique();
            b.Property(u => u.DisplayName).HasColumnName("display_name").HasMaxLength(120).IsRequired();
            b.Property(u => u.PasswordHash).HasColumnName("password_hash").IsRequired();
            b.Property(u => u.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(u => u.IsActive).HasColumnName("is_active");
            b.Property(u => u.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
            b.Property(u => u.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
            b.Property(u => u.Version).HasColumnName("version").IsConcurrencyToken();
            b.Property(u => u.AccessVersion).HasColumnName("access_version");
        });
        modelBuilder.Entity<UserAudit>(b =>
        {
            b.ToTable("user_audits");
            b.HasKey(a => a.Id);
            b.Property(a => a.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(a => a.ActorUserId).HasColumnName("actor_user_id");
            b.Property(a => a.TargetUserId).HasColumnName("target_user_id");
            b.Property(a => a.Action).HasColumnName("action").HasMaxLength(40).IsRequired();
            b.Property(a => a.OldValue).HasColumnName("old_value").HasMaxLength(40).IsRequired();
            b.Property(a => a.NewValue).HasColumnName("new_value").HasMaxLength(40).IsRequired();
            b.Property(a => a.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
            b.HasIndex(a => a.TargetUserId).HasDatabaseName("ix_identity_user_audits_target");
        });
    }
}
