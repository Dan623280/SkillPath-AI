using Learning.Application.DTOs;
using Learning.Application.Interfaces;
using Learning.Infrastructure.Persistence.Seeders;

namespace Learning.Infrastructure.Services;

/// <summary>
/// Registered EXCLUSIVELY in Development when ExternalServices:UseDevelopmentStubs=true.
/// Never active in Production.
/// </summary>
public sealed class DevelopmentIdentityStubClient : IIdentityServiceClient
{
    public Task<UserStatusDto> GetUserStatusAsync(
        Guid userId,
        string? bearerToken,
        CancellationToken cancellationToken = default)
    {
        var isActive = userId != LearningSeedIds.DemoInactiveStudentId;
        return Task.FromResult(new UserStatusDto(userId, isActive));
    }
}

/// <summary>
/// Registered EXCLUSIVELY in Development when ExternalServices:UseDevelopmentStubs=true.
/// Never active in Production.
/// </summary>
public sealed class DevelopmentBillingStubClient : IBillingServiceClient
{
    public Task<SubscriptionAccessDto> GetSubscriptionAccessAsync(
        Guid userId,
        string? bearerToken,
        CancellationToken cancellationToken = default)
    {
        var hasPremium = userId == LearningSeedIds.DemoStudentPremiumId;
        var plan = hasPremium ? "Premium" : "Gratis";
        return Task.FromResult(new SubscriptionAccessDto(userId, plan, hasPremium));
    }
}
