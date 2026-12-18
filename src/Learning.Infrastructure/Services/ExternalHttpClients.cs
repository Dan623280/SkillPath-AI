using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Learning.Application.DTOs;
using Learning.Application.Exceptions;
using Learning.Application.Interfaces;
using Learning.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Learning.Infrastructure.Services;

public sealed class IdentityHttpClient : IIdentityServiceClient
{
    public const string InternalKeyHeaderName = "X-Internal-Service-Key";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly ExternalServicesSettings _settings;
    private readonly ILogger<IdentityHttpClient> _logger;

    public IdentityHttpClient(
        HttpClient httpClient,
        IOptions<ExternalServicesSettings> settings,
        ILogger<IdentityHttpClient> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<UserStatusDto> GetUserStatusAsync(
        Guid userId,
        string? bearerToken,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/users/{userId}/status");
        if (!string.IsNullOrWhiteSpace(bearerToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        if (!string.IsNullOrWhiteSpace(_settings.IdentityInternalApiKey))
        {
            request.Headers.TryAddWithoutValidation(InternalKeyHeaderName, _settings.IdentityInternalApiKey);
        }

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new UnauthorizedException("Identity rejected the provided bearer token.", "Identity.Unauthorized");

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new UserStatusDto(userId, IsActive: false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Identity service returned HTTP {StatusCode} while checking status for user {UserId}.",
                    (int)response.StatusCode,
                    userId);

                throw new ExternalServiceUnavailableException(
                    "Identity",
                    "Identity service could not verify user account status. Operation denied (fail-closed).");
            }

            var payload = await response.Content.ReadFromJsonAsync<IdentityUserStatusPayload>(JsonOptions, cancellationToken);
            if (payload is null)
            {
                throw new ExternalServiceUnavailableException(
                    "Identity",
                    "Identity service returned an empty status payload.");
            }

            var isActive = payload.IsActive ?? payload.Active ?? false;
            return new UserStatusDto(payload.UserId ?? userId, isActive, payload.Role);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogError(ex, "Failed to reach Identity service to verify user {UserId}.", userId);
            throw new ExternalServiceUnavailableException(
                "Identity",
                "Identity service is currently unavailable. Protected operations are denied until connectivity is restored.");
        }
    }

    private sealed record IdentityUserStatusPayload(Guid? UserId, bool? IsActive, bool? Active, string? Role);
}

public sealed class BillingHttpClient : IBillingServiceClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly ILogger<BillingHttpClient> _logger;

    public BillingHttpClient(HttpClient httpClient, ILogger<BillingHttpClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<SubscriptionAccessDto> GetSubscriptionAccessAsync(
        Guid userId,
        string? bearerToken,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/subscriptions/access");
        if (!string.IsNullOrWhiteSpace(bearerToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new UnauthorizedException("Billing rejected the provided bearer token.", "Billing.Unauthorized");

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Billing service returned HTTP {StatusCode} while checking Premium access for user {UserId}.",
                    (int)response.StatusCode,
                    userId);

                throw new ExternalServiceUnavailableException(
                    "Billing",
                    "Billing service could not verify subscription access. Premium access denied (fail-closed).");
            }

            var payload = await response.Content.ReadFromJsonAsync<SubscriptionAccessDto>(JsonOptions, cancellationToken);
            if (payload is null)
            {
                throw new ExternalServiceUnavailableException(
                    "Billing",
                    "Billing service returned an empty subscription access payload.");
            }

            return payload;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogError(ex, "Failed to reach Billing service to verify subscription access for user {UserId}.", userId);
            throw new ExternalServiceUnavailableException(
                "Billing",
                "Billing service is currently unavailable. Premium access verification cannot proceed.");
        }
    }
}
