using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Assessment.Infrastructure.Persistence;

/// <summary>Usado solo por <c>dotnet ef</c> (no requiere base de datos viva para crear migraciones).</summary>
public sealed class AssessmentDbContextFactory : IDesignTimeDbContextFactory<AssessmentDbContext>
{
    public AssessmentDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__AssessmentDb")
                 ?? "Host=localhost;Port=5432;Database=skillpath;Username=postgres;Password=postgres";
        var builder = new DbContextOptionsBuilder<AssessmentDbContext>();
        builder.ConfigureAssessment(cs);
        return new AssessmentDbContext(builder.Options);
    }
}
