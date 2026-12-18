using Billing.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Billing.API.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Ocurrió un error al procesar la solicitud.");

            await HandleExceptionAsync(context, exception);
        }
    }

    private static async Task HandleExceptionAsync(
        HttpContext context,
        Exception exception)
    {
        var (statusCode, title, detail) = exception switch
        {
            DomainException =>
                (StatusCodes.Status400BadRequest,
                    "Error de validación",
                    exception.Message),

            ArgumentException =>
                (StatusCodes.Status400BadRequest,
                    "Solicitud incorrecta",
                    exception.Message),

            KeyNotFoundException =>
                (StatusCodes.Status404NotFound,
                    "Recurso no encontrado",
                    exception.Message),

            _ =>
                (StatusCodes.Status500InternalServerError,
                    "Error interno del servidor",
                    "Ocurrió un error inesperado al procesar la solicitud.")
        };

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };

        await context.Response.WriteAsJsonAsync(
            problemDetails,
            options: null,
            contentType: "application/problem+json");
    }
}