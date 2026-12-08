using MediatR;
using Microsoft.Extensions.Logging;
using PaymentService.Application.Features.Payments.Common;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Interfaces;
using PaymentService.Domain.ValueObjects;

namespace PaymentService.Application.Features.Payments.Commands.ProcessPayment;

public class ProcessPaymentCommandHandler : IRequestHandler<ProcessPaymentCommand, PaymentDto>
{
    private readonly IPaymentRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ProcessPaymentCommandHandler> _logger;

    public ProcessPaymentCommandHandler(
        IPaymentRepository repository,
        IUnitOfWork unitOfWork,
        ILogger<ProcessPaymentCommandHandler> logger)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<PaymentDto> Handle(ProcessPaymentCommand request, CancellationToken cancellationToken)
    {
        // Si la orden ya tiene un pago, se devuelve el existente
        // para no registrar el mismo pago dos veces
        // (por ejemplo, si se reintenta la llamada).
        var existing = await _repository.GetByOrderIdAsync(request.OrderId, cancellationToken);
        if (existing is not null)
        {
            _logger.LogInformation("La orden {OrderId} ya tenía un pago ({Status}); se devuelve el mismo",
                request.OrderId, existing.Status);
            return PaymentDto.FromEntity(existing);
        }

        // Se crea el pago
        var payment = Payment.Process(request.OrderId, Money.Create(request.Amount, request.Currency));

        await _repository.AddAsync(payment, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Pago {TransactionId} de la orden {OrderId}: {Status}",
            payment.TransactionId, payment.OrderId, payment.Status);

        return PaymentDto.FromEntity(payment);
    }
}
