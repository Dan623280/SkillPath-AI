using Billing.Application.UseCases.Payments;
using Microsoft.AspNetCore.Mvc;

namespace Billing.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentsController : ControllerBase
{
    private readonly GetPaymentHistoryUseCase _getPaymentHistoryUseCase;

    public PaymentsController(
        GetPaymentHistoryUseCase getPaymentHistoryUseCase)
    {
        _getPaymentHistoryUseCase = getPaymentHistoryUseCase;
    }

    // Consultar el historial de pagos del usuario.
    [HttpGet("history")]
    public async Task<IActionResult> GetPaymentHistory()
    {
        // Temporal: posteriormente obtendremos el usuario desde JWT.
        Guid userId = Guid.NewGuid();

        var payments =
            await _getPaymentHistoryUseCase.ExecuteAsync(userId);

        return Ok(payments);
    }
}