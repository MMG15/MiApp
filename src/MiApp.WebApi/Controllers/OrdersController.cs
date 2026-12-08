using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiApp.Application.Features.Ordenes.Commands.ConfirmarOrden;
using MiApp.Application.Features.Ordenes.Commands.CrearOrden;
using MiApp.Application.Features.Ordenes.Queries.GetAllOrdenes;
using MiApp.Application.Features.Ordenes.Queries.GetMisOrdenes;
using MiApp.Application.Features.Ordenes.Queries.GetOrdenById;
using MiApp.WebApi.Extensions;

namespace MiApp.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]   // -> /api/orders
[Authorize]                   // requiere autenticación
public class OrdersController : ControllerBase
{
    private readonly IMediator _mediator;

    public OrdersController(IMediator mediator) => _mediator = mediator;

    /// <summary>Crear una orden.</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CrearOrdenRequest request, CancellationToken ct)
    {
        var command = new CrearOrdenCommand(User.GetUserId(), request.Items);
        var result = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    /// <summary>
    /// Confirmar (pagar) una orden.
    /// Devuelve el resultado del pago.
    /// Puede devolver error si el servicio de pagos no está disponible.
    /// </summary>
    [HttpPost("{id:guid}/confirm")]
    public async Task<IActionResult> Confirm(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new ConfirmarOrdenCommand(id, User.GetUserId()), ct);
        return Ok(result);
    }

    /// <summary>Ver una orden.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var query = new GetOrdenByIdQuery(id, User.GetUserId(), User.IsInRole("Admin"));
        return Ok(await _mediator.Send(query, ct));
    }

    /// <summary>Las órdenes del usuario logueado.</summary>
    [HttpGet("my")]
    public async Task<IActionResult> GetMine(CancellationToken ct)
        => Ok(await _mediator.Send(new GetMisOrdenesQuery(User.GetUserId()), ct));

    /// <summary>Todas las órdenes (Admin).</summary>
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => Ok(await _mediator.Send(new GetAllOrdenesQuery(), ct));
}

/// <summary>Datos para crear una orden.</summary>
public record CrearOrdenRequest(List<OrderItemInput> Items);
