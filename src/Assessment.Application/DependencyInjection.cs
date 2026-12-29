using Assessment.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Assessment.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IEvaluationService, EvaluationService>();
        services.AddScoped<IAttemptService, AttemptService>();
        services.AddScoped<IChallengeService, ChallengeService>();
        services.AddScoped<IUnderstandingCheckService, UnderstandingCheckService>();
        services.AddScoped<IFeedbackService, FeedbackService>();
        services.AddScoped<IProgressService, ProgressService>();
        return services;
    }
}
