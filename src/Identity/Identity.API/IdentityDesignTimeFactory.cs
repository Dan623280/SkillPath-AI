using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using SkillPath.Identity.Infrastructure;

namespace SkillPath.Identity.Api;

public sealed class IdentityDesignTimeFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<Program>(optional: true)
            .AddEnvironmentVariables()
            .Build();
        var connection = configuration.GetConnectionString("Identity")
            ?? throw new InvalidOperationException("Configura ConnectionStrings:Identity.");
        var builder = new DbContextOptionsBuilder<IdentityDbContext>();
        IdentityDbContext.UseIdentityPostgres(builder, connection);
        return new IdentityDbContext(builder.Options);
    }
}
