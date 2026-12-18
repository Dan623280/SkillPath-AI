using Billing.Application.UseCases.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Billing.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Alumno")]
public class PaymentsController : ControllerBase
{
    private readonly GetPaymentHistoryUseCase _getPaymentHistoryUseCase;

    public PaymentsController(
        GetPaymentHistoryUseCase getPaymentHistoryUseCase)
    {
        _getPaymentHistoryUseCase = getPaymentHistoryUseCase;
    }

    // Consultar el historial de pagos del alumno autenticado.
    [HttpGet("history")]
    public async Task<IActionResult> GetPaymentHistory()
    {
        Guid? userId = GetAuthenticatedUserId();

        if (userId is null)
            return Unauthorized("No se pudo identificar al usuario autenticado.");

        var payments =
            await _getPaymentHistoryUseCase.ExecuteAsync(userId.Value);

        return Ok(payments);
    }

    // Obtener el identificador desde el claim "sub" del JWT.
    private Guid? GetAuthenticatedUserId()
    {
        string? userId = User.FindFirst("sub")?.Value;

        if (Guid.TryParse(userId, out Guid parsedUserId))
            return parsedUserId;

        return null;
    }
}