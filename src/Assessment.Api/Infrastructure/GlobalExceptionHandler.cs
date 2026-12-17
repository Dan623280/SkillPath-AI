using System.Diagnostics;
using Assessment.Application.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Assessment.Api.Infrastructure;

/// <summary>
/// Traduce excepciones a <c>ProblemDetails</c> (status, title, detail, traceId).
/// Nunca expone mensajes internos, cadenas de conexión ni stack traces.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        int status;
        string title, detail;

        switch (exception)
        {
            case AppException app:
                (status, title, detail) = (app.StatusCode, app.Title, app.Message);
                break;
            case UnauthorizedAccessException:
                (status, title, detail) = (401, "No autenticado", "Token inválido o incompleto.");
                break;
            case DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }:
                (status, title, detail) = (409, "Conflicto", "El recurso ya existe o fue modificado por otra solicitud.");
                break;
            case OperationCanceledException when context.RequestAborted.IsCancellationRequested:
                return true; // cliente canceló
            default:
                logger.LogError(exception, "Error no controlado");
                (status, title, detail) = (500, "Error interno", "Ocurrió un error inesperado.");
                break;
        }

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = detail,
                Extensions = { ["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier }
            }
        });
    }
}
