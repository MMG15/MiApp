namespace MiApp.Application.Contracts.Infrastructure;

/// <summary>
/// Cliente del servicio de pagos.
/// Define la operación para procesar un pago.
/// La implementación está en Infrastructure.
/// </summary>
public interface IPaymentClient
{
    /// <exception cref="Common.Exceptions.ServiceUnavailableException">
    /// Si el servicio no está disponible.
    /// </exception>
    Task<PaymentResult> ProcessPaymentAsync(PaymentRequest request, CancellationToken ct = default);
}

/// <summary>Datos del pago a procesar.</summary>
public record PaymentRequest(Guid OrderId, decimal Amount, string Currency);

/// <summary>Resultado del pago.</summary>
public record PaymentResult(bool Approved, string TransactionId, string? Reason);
