using MediatR;
using MiApp.Application.Common.Exceptions;
using MiApp.Application.Contracts.Infrastructure;
using MiApp.Domain.Entities;
using MiApp.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace MiApp.Application.Features.Ordenes.Commands.ConfirmarOrden;

/// <summary>
/// Confirma una orden:
/// 1. Busca la orden.
/// 2. Verifica que se pueda pagar.
/// 3. Solicita el pago.
/// 4. Actualiza el estado de la orden.
/// 5. Guarda los cambios.
/// </summary>
public class ConfirmarOrdenCommandHandler : IRequestHandler<ConfirmarOrdenCommand, ConfirmarOrdenResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IProductRepository _productRepository;
    private readonly IPaymentClient _paymentClient;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ConfirmarOrdenCommandHandler> _logger;

    public ConfirmarOrdenCommandHandler(
        IOrderRepository orderRepository,
        IProductRepository productRepository,
        IPaymentClient paymentClient,
        IUnitOfWork unitOfWork,
        ILogger<ConfirmarOrdenCommandHandler> logger)
    {
        _orderRepository = orderRepository;
        _productRepository = productRepository;
        _paymentClient = paymentClient;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<ConfirmarOrdenResponse> Handle(ConfirmarOrdenCommand request, CancellationToken cancellationToken)
    {
        // 1. Buscar la orden
        var order = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), request.OrderId);

        if (!order.BelongsTo(request.UserId))
            throw new ForbiddenAccessException("No podés confirmar una orden que no es tuya.");

        // 2. Verificar que se pueda pagar
        //    antes de solicitar el pago.
        order.EnsureCanBePaid();

        // 3. Solicitar el pago
        //    Si el servicio no responde, se lanza una excepción
        //    y no se guardan cambios.
        var payment = await _paymentClient.ProcessPaymentAsync(
            new PaymentRequest(order.Id, order.Total.Amount, order.Total.Currency),
            cancellationToken);

        // 4. Actualizar la orden según el resultado
        string mensaje;
        if (payment.Approved)
        {
            order.MarkAsPaid(payment.TransactionId);
            mensaje = "Pago aprobado. La orden quedó pagada.";
        }
        else
        {
            order.MarkPaymentRejected(payment.TransactionId);

            // Pago rechazado: se devuelve el stock
            foreach (var item in order.Items)
            {
                var product = await _productRepository.GetByIdAsync(item.ProductId, cancellationToken);
                product?.AddStock(item.Quantity);
            }

            mensaje = $"Pago rechazado: {(payment.Reason ?? "sin motivo informado").TrimEnd('.')}. Se devolvió el stock.";
        }

        // 5. Guardar los cambios
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Orden {OrderId} -> {Status} (transacción {TransactionId})",
            order.Id, order.Status, order.TransactionId);

        return new ConfirmarOrdenResponse(
            order.Id, order.Status.ToString(), order.Total.Amount, order.TransactionId, mensaje);
    }
}
