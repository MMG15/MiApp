using MediatR;

namespace MiApp.Application.Features.Ordenes.Commands.ConfirmarOrden;

/// <summary>
/// Confirma (paga) una orden.
/// </summary>
public record ConfirmarOrdenCommand(Guid OrderId, Guid UserId) : IRequest<ConfirmarOrdenResponse>;
