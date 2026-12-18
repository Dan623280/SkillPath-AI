using Billing.Application.UseCases.Payments;
using Billing.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Billing.API.Controllers;

[ApiController]
[Route("api/admin/payments")]
[Authorize(Roles = "Administrador")]
public class AdminPaymentsController : ControllerBase
{
    private readonly GetAllPaymentsUseCase _getAllPaymentsUseCase;
    private readonly GetPaymentsByStatusUseCase _getPaymentsByStatusUseCase;

    public AdminPaymentsController(
        GetAllPaymentsUseCase getAllPaymentsUseCase,
        GetPaymentsByStatusUseCase getPaymentsByStatusUseCase)
    {
        _getAllPaymentsUseCase = getAllPaymentsUseCase;
        _getPaymentsByStatusUseCase = getPaymentsByStatusUseCase;
    }

    // Consultar todos los intentos de pago.
    [HttpGet]
    public async Task<IActionResult> GetAllPayments()
    {
        var payments = await _getAllPaymentsUseCase.ExecuteAsync();

        return Ok(payments);
    }

    // Consultar intentos de pago por estado.
    [HttpGet("status/{status}")]
    public async Task<IActionResult> GetPaymentsByStatus(
        PaymentStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Estado de pago no válido",
                Detail = "El estado de pago especificado no existe."
            });
        }

        var payments =
            await _getPaymentsByStatusUseCase.ExecuteAsync(status);

        return Ok(payments);
    }
}