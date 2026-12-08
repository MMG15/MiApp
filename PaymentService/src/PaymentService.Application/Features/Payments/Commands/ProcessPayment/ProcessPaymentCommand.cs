using MediatR;
using PaymentService.Application.Features.Payments.Common;

namespace PaymentService.Application.Features.Payments.Commands.ProcessPayment;

/// <summary>Comando para procesar un pago.</summary>
public record ProcessPaymentCommand(Guid OrderId, decimal Amount, string Currency) : IRequest<PaymentDto>;
