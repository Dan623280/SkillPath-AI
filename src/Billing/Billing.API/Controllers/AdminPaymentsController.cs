using Billing.Application.UseCases.Payments;
using Microsoft.AspNetCore.Mvc;

namespace Billing.API.Controllers;

[ApiController]
[Route("api/admin/payments")]
public class AdminPaymentsController : ControllerBase
{
    private readonly GetAllPaymentsUseCase _getAllPaymentsUseCase;

    public AdminPaymentsController(
        GetAllPaymentsUseCase getAllPaymentsUseCase)
    {
        _getAllPaymentsUseCase = getAllPaymentsUseCase;
    }

    // Consultar todos los intentos de pago.
    [HttpGet]
    public async Task<IActionResult> GetAllPayments()
    {
        var payments = await _getAllPaymentsUseCase.ExecuteAsync();

        return Ok(payments);
    }
}