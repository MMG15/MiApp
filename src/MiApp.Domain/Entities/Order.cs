using MiApp.Domain.Enums;
using MiApp.Domain.Exceptions;
using MiApp.Domain.ValueObjects;

namespace MiApp.Domain.Entities;

public class Order : BaseEntity
{
    // Ítems de la orden
    // (se agregan con AddItem).
    private readonly List<OrderItem> _items = new();

    public Guid UserId { get; private set; }
    public OrderStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public string? TransactionId { get; private set; }
    public DateTime? PaymentProcessedAt { get; private set; }

    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    // Total de la orden
    public Money Total => _items.Aggregate(Money.Zero(), (total, item) => total.Add(item.Subtotal));

    private Order() { }

    public static Order Create(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new DomainException("El usuario es obligatorio.");

        return new Order
        {
            UserId = userId,
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void AddItem(Guid productId, int quantity, decimal unitPrice)
    {
        if (Status != OrderStatus.Pending)
            throw new DomainException("Solo se pueden agregar ítems a una orden pendiente.");

        _items.Add(OrderItem.Create(productId, quantity, unitPrice));
    }

    public bool BelongsTo(Guid userId) => UserId == userId;

    // Verifica que la orden se pueda pagar
    public void EnsureCanBePaid()
    {
        if (Status != OrderStatus.Pending)
            throw new DomainException(
                $"Solo se pueden confirmar órdenes en estado Pending. Estado actual: {Status}.");
        if (_items.Count == 0)
            throw new DomainException("La orden debe tener al menos un ítem.");
    }

    // Marca la orden como pagada
    public void MarkAsPaid(string transactionId)
    {
        EnsureCanBePaid();
        if (string.IsNullOrWhiteSpace(transactionId))
            throw new DomainException("Un pago aprobado debe tener un número de transacción.");

        Status = OrderStatus.Paid;
        TransactionId = transactionId;
        PaymentProcessedAt = DateTime.UtcNow;
    }

    // Marca el pago como rechazado
    public void MarkPaymentRejected(string? transactionId)
    {
        EnsureCanBePaid();

        Status = OrderStatus.PaymentRejected;
        TransactionId = transactionId;
        PaymentProcessedAt = DateTime.UtcNow;
    }
}
