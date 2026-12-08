using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentService.Application.Features.Payments.Commands.ProcessPayment;
using PaymentService.Application.Features.Payments.Queries.GetAllPayments;
using PaymentService.Application.Features.Payments.Queries.GetPaymentByOrderId;

namespace PaymentService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]   // -> /api/payments
[Authorize]                   // requiere autenticación
public class PaymentsController : ControllerBase
{
    private readonly IMediator _mediator;

    public PaymentsController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Procesa el pago de una orden.
    /// Devuelve el resultado del pago.
    /// Si la orden ya tiene un pago, devuelve el existente.
    /// </summary>
    [HttpPost("process")]
    public async Task<IActionResult> Process([FromBody] ProcessPaymentRequest request, CancellationToken ct)
    {
        var command = new ProcessPaymentCommand(request.OrderId, request.Amount, request.Currency ?? "ARS");
        return Ok(await _mediator.Send(command, ct));
    }

    /// <summary>Consultar el pago de una orden.</summary>
    [HttpGet("order/{orderId:guid}")]
    public async Task<IActionResult> GetByOrderId(Guid orderId, CancellationToken ct)
        => Ok(await _mediator.Send(new GetPaymentByOrderIdQuery(orderId), ct));

    /// <summary>Listar todos los pagos procesados.</summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => Ok(await _mediator.Send(new GetAllPaymentsQuery(), ct));
}

/// <summary>Datos para procesar un pago.</summary>
public record ProcessPaymentRequest(Guid OrderId, decimal Amount, string? Currency);
