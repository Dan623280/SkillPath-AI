using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace SkillPath.Identity.Infrastructure.Migrations;

[DbContext(typeof(IdentityDbContext))]
public sealed class IdentityDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
        => InitialIdentityModel.Build(modelBuilder);
}

// Modelo congelado de esta migración. Las próximas migraciones deben generar un nuevo snapshot.
internal static class InitialIdentityModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("identity")
            .HasAnnotation("ProductVersion", "10.0.16")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);
        NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

        modelBuilder.Entity("SkillPath.Identity.Domain.User", b =>
        {
            b.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid").HasColumnName("id");
            b.Property<string>("Email").IsRequired().HasMaxLength(254).HasColumnType("character varying(254)").HasColumnName("email");
            b.Property<string>("NormalizedEmail").IsRequired().HasMaxLength(254).HasColumnType("character varying(254)").HasColumnName("normalized_email");
            b.Property<string>("DisplayName").IsRequired().HasMaxLength(120).HasColumnType("character varying(120)").HasColumnName("display_name");
            b.Property<string>("PasswordHash").IsRequired().HasColumnType("text").HasColumnName("password_hash");
            b.Property<string>("Role").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)").HasColumnName("role");
            b.Property<bool>("IsActive").HasColumnType("boolean").HasColumnName("is_active");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone").HasColumnName("updated_at");
            b.Property<Guid>("Version").IsConcurrencyToken().HasColumnType("uuid").HasColumnName("version");
            b.Property<Guid>("AccessVersion").HasColumnType("uuid").HasColumnName("access_version");
            b.HasKey("Id");
            b.HasIndex("NormalizedEmail").IsUnique().HasDatabaseName("ux_identity_users_normalized_email");
            b.ToTable("users", "identity");
        });

        modelBuilder.Entity("SkillPath.Identity.Domain.UserAudit", b =>
        {
            b.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid").HasColumnName("id");
            b.Property<Guid>("ActorUserId").HasColumnType("uuid").HasColumnName("actor_user_id");
            b.Property<Guid>("TargetUserId").HasColumnType("uuid").HasColumnName("target_user_id");
            b.Property<string>("Action").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)").HasColumnName("action");
            b.Property<string>("OldValue").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)").HasColumnName("old_value");
            b.Property<string>("NewValue").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)").HasColumnName("new_value");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at");
            b.HasKey("Id");
            b.HasIndex("TargetUserId").HasDatabaseName("ix_identity_user_audits_target");
            b.ToTable("user_audits", "identity");
        });
    }
}
