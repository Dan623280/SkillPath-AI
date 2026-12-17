namespace Assessment.Application.Exceptions;

/// <summary>Base de excepciones de negocio, mapeadas a ProblemDetails en la capa API.</summary>
public abstract class AppException : Exception
{
    protected AppException(int statusCode, string title, string detail) : base(detail)
    {
        StatusCode = statusCode;
        Title = title;
    }

    public int StatusCode { get; }
    public string Title { get; }
}

public sealed class ValidationException(string detail) : AppException(400, "Solicitud inválida", detail);
public sealed class ForbiddenException(string detail) : AppException(403, "Acceso denegado", detail);
public sealed class NotFoundException(string detail) : AppException(404, "Recurso no encontrado", detail);
public sealed class ConflictException(string detail) : AppException(409, "Conflicto", detail);
public sealed class ServiceUnavailableException(string detail) : AppException(503, "Servicio no disponible", detail);
