using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Learning.Application.Interfaces;
using Learning.Domain.Abstractions;
using Learning.Infrastructure.Configuration;
using Learning.Infrastructure.Persistence;
using Learning.Infrastructure.Persistence.Repositories;
using Learning.Infrastructure.Persistence.Seeders;
using Learning.Infrastructure.Services;

namespace Learning.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Database connection string 'DefaultConnection' is not configured.");

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        services.AddDbContext<LearningDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(LearningDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable(
                    LearningDbContext.MigrationsHistoryTableName,
                    LearningDbContext.SchemaName);
                npgsql.CommandTimeout(30);
            });
        });

        services.AddScoped(typeof(IRepository<>), typeof(GenericRepository<>));
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<IModuleRepository, ModuleRepository>();
        services.AddScoped<ILessonRepository, LessonRepository>();
        services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IDbSeeder, LearningDbSeeder>();

        var externalSection = configuration.GetSection(ExternalServicesSettings.SectionName);
        services.Configure<ExternalServicesSettings>(externalSection);
        var externalSettings = externalSection.Get<ExternalServicesSettings>() ?? new ExternalServicesSettings();

        // Development stubs are strictly gated to ASPNETCORE_ENVIRONMENT=Development.
        if (isDevelopment && externalSettings.UseDevelopmentStubs)
        {
            services.AddScoped<IIdentityServiceClient, DevelopmentIdentityStubClient>();
            services.AddScoped<IBillingServiceClient, DevelopmentBillingStubClient>();
        }
        else
        {
            var timeout = TimeSpan.FromSeconds(Math.Clamp(externalSettings.TimeoutSeconds, 1, 60));

            services.AddHttpClient<IIdentityServiceClient, IdentityHttpClient>(client =>
            {
                client.BaseAddress = new Uri(EnsureTrailingSlash(externalSettings.IdentityBaseUrl));
                client.Timeout = timeout;
            });

            services.AddHttpClient<IBillingServiceClient, BillingHttpClient>(client =>
            {
                client.BaseAddress = new Uri(EnsureTrailingSlash(externalSettings.BillingBaseUrl));
                client.Timeout = timeout;
            });
        }

        return services;
    }

    private static string EnsureTrailingSlash(string baseUrl) =>
        baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/";
}
