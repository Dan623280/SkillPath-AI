using Assessment.Application.Interfaces;
using Assessment.Domain.Repositories;
using Assessment.Infrastructure.Clients;
using Assessment.Infrastructure.Persistence;
using Assessment.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Assessment.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("AssessmentDb")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:AssessmentDb.");

        services.AddDbContext<AssessmentDbContext>(o => o.ConfigureAssessment(connectionString));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AssessmentDbContext>());
        services.AddScoped<IEvaluationRepository, EvaluationRepository>();
        services.AddScoped<IAttemptRepository, AttemptRepository>();
        services.AddScoped<IChallengeRepository, ChallengeRepository>();
        services.AddScoped<IUnderstandingCheckRepository, UnderstandingCheckRepository>();
        services.AddScoped<IFeedbackRepository, FeedbackRepository>();
        services.AddScoped<IProgressRepository, ProgressRepository>();

        // Learning: mock local intercambiable por el HttpClient real (Services:Learning:UseMock).
        if (config.GetValue("Services:Learning:UseMock", false))
        {
            services.Configure<MockLearningOptions>(config.GetSection("Services:Learning:Mock"));
            services.AddSingleton<ILearningServiceClient, MockLearningClient>();
        }
        else
        {
            var baseUrl = config["Services:Learning:BaseUrl"] ?? "http://learning-api:5003";
            services.AddHttpClient<ILearningServiceClient, LearningHttpClient>(c =>
            {
                c.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
                c.Timeout = TimeSpan.FromSeconds(config.GetValue("Services:Learning:TimeoutSeconds", 5));
            });
        }

        return services;
    }

    /// <summary>Npgsql + snake_case + historial de migraciones dentro del esquema <c>assessment</c>.</summary>
    public static DbContextOptionsBuilder ConfigureAssessment(this DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", AssessmentDbContext.SchemaName))
            .UseSnakeCaseNamingConvention();
}
