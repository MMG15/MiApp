using MediatR;
using PaymentService.Application.Features.Payments.Common;

namespace PaymentService.Application.Features.Payments.Queries.GetAllPayments;

/// <summary>Lista todos los pagos.</summary>
public record GetAllPaymentsQuery() : IRequest<IReadOnlyList<PaymentDto>>;
