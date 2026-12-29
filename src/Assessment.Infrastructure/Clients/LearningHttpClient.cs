using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Assessment.Application.Exceptions;
using Assessment.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace Assessment.Infrastructure.Clients;

/// <summary>Cliente HTTP real hacia Learning. Propaga el header Authorization del usuario.</summary>
public sealed class LearningHttpClient(HttpClient http, ILogger<LearningHttpClient> logger) : ILearningServiceClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<CourseAccessDto?> GetCourseAccessAsync(Guid courseId, string? bearerToken, CancellationToken ct = default)
    {
        using var response = await SendAsync($"api/courses/{courseId}/access", bearerToken, ct);
        if (response is null) return null;
        return await ReadAsync<CourseAccessDto>(response, ct);
    }

    public async Task<LessonInfoDto?> GetLessonAsync(Guid lessonId, string? bearerToken, CancellationToken ct = default)
    {
        using var response = await SendAsync($"api/lessons/{lessonId}", bearerToken, ct);
        if (response is null) return null;
        return await ReadAsync<LessonInfoDto>(response, ct);
    }

    /// <returns><c>null</c> cuando Learning responde 404.</returns>
    private async Task<HttpResponseMessage?> SendAsync(string path, string? bearerToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (!string.IsNullOrWhiteSpace(bearerToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Learning no responde ({Path})", path);
            throw new ServiceUnavailableException("El servicio Learning no está disponible. Intente nuevamente más tarde.");
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            response.Dispose();
            return null;
        }
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            var status = response.StatusCode;
            response.Dispose();
            if (status == HttpStatusCode.Forbidden)
                throw new ForbiddenException("Learning denegó el acceso al recurso solicitado.");
            throw new ServiceUnavailableException("Learning rechazó las credenciales propagadas.");
        }
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Learning respondió {Status} en {Path}", (int)response.StatusCode, path);
            response.Dispose();
            throw new ServiceUnavailableException("El servicio Learning respondió con un error inesperado.");
        }
        return response;
    }

    private async Task<T?> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(Json, ct);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Respuesta inválida de Learning");
            throw new ServiceUnavailableException("El servicio Learning devolvió una respuesta inválida.");
        }
    }
}
