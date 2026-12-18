namespace Learning.Infrastructure.Configuration;

public sealed class ExternalServicesSettings
{
    public const string SectionName = "ExternalServices";

    public string IdentityBaseUrl { get; set; } = "http://localhost:5001";
    public string BillingBaseUrl { get; set; } = "http://localhost:5002";
    public int TimeoutSeconds { get; set; } = 5;

    /// <summary>
    /// Only honored when ASPNETCORE_ENVIRONMENT=Development. Production always uses real HTTP clients (fail-closed 503).
    /// </summary>
    public bool UseDevelopmentStubs { get; set; }

    /// <summary>
    /// Optional internal credential forwarded to Identity.API (GET /api/users/{id}/status) if configured by the Identity team.
    /// </summary>
    public string IdentityInternalApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Scoped internal credential allowing ONLY Support.API to invoke catalog index repair (RB-07).
    /// </summary>
    public string InternalSupportApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Scoped internal credential allowing ONLY Tutors.API (Leonela) to read published course content contracts.
    /// </summary>
    public string InternalTutorsApiKey { get; set; } = string.Empty;
}
