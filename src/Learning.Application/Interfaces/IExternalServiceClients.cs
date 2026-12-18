using Learning.Application.DTOs;

namespace Learning.Application.Interfaces;

public interface IIdentityServiceClient
{
    Task<UserStatusDto> GetUserStatusAsync(Guid userId, string? bearerToken, CancellationToken cancellationToken = default);
}

public interface IBillingServiceClient
{
    Task<SubscriptionAccessDto> GetSubscriptionAccessAsync(Guid userId, string? bearerToken, CancellationToken cancellationToken = default);
}
