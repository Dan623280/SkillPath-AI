using Billing.Application.UseCases.Administration;
using Billing.Application.UseCases.Payments;
using Billing.Application.UseCases.Plans;
using Billing.Application.UseCases.Subscriptions;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services)
    {
        // Plans
        services.AddScoped<CreatePlanUseCase>();
        services.AddScoped<GetAvailablePlansUseCase>();
        services.AddScoped<GetPlanByIdUseCase>();

        // Subscriptions
        services.AddScoped<ActivateSubscriptionUseCase>();
        services.AddScoped<CancelSubscriptionUseCase>();
        services.AddScoped<GetCurrentSubscriptionUseCase>();
        services.AddScoped<GetSubscriptionHistoryUseCase>();
        services.AddScoped<GetSubscriptionAccessUseCase>();

        // Administration
        services.AddScoped<GetAllSubscriptionsUseCase>();
        services.AddScoped<GetSubscriptionsByStatusUseCase>();

        // Payments
        services.AddScoped<GetPaymentHistoryUseCase>();
        services.AddScoped<GetAllPaymentsUseCase>();
        services.AddScoped<GetPaymentsByStatusUseCase>();

        return services;
    }
}