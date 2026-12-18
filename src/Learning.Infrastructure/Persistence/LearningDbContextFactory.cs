using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Learning.Infrastructure.Persistence;

public sealed class LearningDbContextFactory : IDesignTimeDbContextFactory<LearningDbContext>
{
    public LearningDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=skillpath_dev;Username=postgres;Password=postgres";

        var optionsBuilder = new DbContextOptionsBuilder<LearningDbContext>();
        optionsBuilder.UseNpgsql(connectionString, npgsql =>
        {
            npgsql.MigrationsAssembly(typeof(LearningDbContext).Assembly.FullName);
            npgsql.MigrationsHistoryTable(LearningDbContext.MigrationsHistoryTableName, LearningDbContext.SchemaName);
        });

        return new LearningDbContext(optionsBuilder.Options);
    }
}
