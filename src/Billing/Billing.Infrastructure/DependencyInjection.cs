using Billing.Application.Interfaces;
using Billing.Application.Interfaces.Payments;
using Billing.Application.Interfaces.Repositories;
using Billing.Infrastructure.Payments;
using Billing.Infrastructure.Persistence;
using Billing.Infrastructure.Persistence.Repositories;
using Billing.Infrastructure.Persistence.Seed;
using Billing.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "La cadena de conexión 'DefaultConnection' no fue encontrada.");
        }

        services.AddDbContext<BillingDbContext>(options =>
        {
            options.UseNpgsql(
                connectionString,
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        "billing");
                });

            options.UseSnakeCaseNamingConvention();
        });

        // Registrar repositorios.
        services.AddScoped<IPlanRepository, PlanRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IPaymentAttemptRepository, PaymentAttemptRepository>();

        // Registrar UnitOfWork.
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Registrar simulador de pagos.
        services.AddScoped<IPaymentSimulator, PaymentSimulator>();

        // Registrar inicializador de planes.
        services.AddScoped<BillingDataSeeder>();

        // Registrar servicio de vencimiento de suscripciones.
        services.AddScoped<SubscriptionExpirationService>();

        // Registrar proceso automático de vencimiento.
        services.AddHostedService<SubscriptionExpirationBackgroundService>();

        return services;
    }
}