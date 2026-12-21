using MiApp.Application.Common.Exceptions;
using MiApp.Application.Contracts.Infrastructure;
using MiApp.Application.Features.Ordenes.Commands.ConfirmarOrden;
using MiApp.Domain.Entities;
using MiApp.Domain.Enums;
using MiApp.Domain.Exceptions;
using MiApp.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace MiApp.UnitTests;

/// <summary>
/// The order-confirmation use case: the one place where the e-commerce talks to PaymentService.
/// Hand-written fakes keep the tests readable and free of mocking libraries.
/// </summary>
public class ConfirmarOrdenHandlerTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Product _product = Product.Create("Mouse", "Optical", 15_000m, 10);
    private readonly FakeOrders _orders = new();
    private readonly FakeProducts _products = new();
    private readonly FakeUnitOfWork _uow = new();

    public ConfirmarOrdenHandlerTests() => _products.Items.Add(_product);

    private Order PendingOrder(int qty = 2)
    {
        _product.RemoveStock(qty); // what CrearOrden does when the order is created
        var order = Order.Create(_userId);
        order.AddItem(_product.Id, qty, _product.Price);
        _orders.Items.Add(order);
        return order;
    }

    private ConfirmarOrdenCommandHandler Handler(IPaymentClient payments) =>
        new(_orders, _products, payments, _uow, NullLogger<ConfirmarOrdenCommandHandler>.Instance);

    [Fact]
    public async Task Approved_payment_marks_order_paid_and_saves()
    {
        var order = PendingOrder();
        var payments = new FakePayments(new PaymentResult(true, "TX-AAAA1111", null));

        var result = await Handler(payments).Handle(new(order.Id, _userId), default);

        Assert.Equal("Paid", result.Estado);
        Assert.Equal("TX-AAAA1111", result.TransactionId);
        Assert.Equal(30_000m, payments.LastRequest!.Amount);
        Assert.Equal(1, _uow.Saves);
        Assert.Equal(8, _product.Stock);
    }

    [Fact]
    public async Task Rejected_payment_returns_stock()
    {
        var order = PendingOrder(qty: 3);
        var payments = new FakePayments(new PaymentResult(false, "TX-BBBB2222", "Over the limit."));

        var result = await Handler(payments).Handle(new(order.Id, _userId), default);

        Assert.Equal(OrderStatus.PaymentRejected, order.Status);
        Assert.Contains("Over the limit", result.Mensaje);
        Assert.Equal(10, _product.Stock);
        Assert.Equal(1, _uow.Saves);
    }

    [Fact]
    public async Task Payment_service_down_leaves_order_pending_and_saves_nothing()
    {
        var order = PendingOrder();
        var payments = new FakePayments(new ServiceUnavailableException("down"));

        await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => Handler(payments).Handle(new(order.Id, _userId), default));

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(0, _uow.Saves);
    }

    [Fact]
    public async Task Another_users_order_is_forbidden_and_never_charged()
    {
        var order = PendingOrder();
        var payments = new FakePayments(new PaymentResult(true, "TX-1", null));

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => Handler(payments).Handle(new(order.Id, Guid.NewGuid()), default));

        Assert.Null(payments.LastRequest);
    }

    [Fact]
    public async Task Already_paid_order_is_not_charged_twice()
    {
        var order = PendingOrder();
        order.MarkAsPaid("TX-OLD");
        var payments = new FakePayments(new PaymentResult(true, "TX-NEW", null));

        await Assert.ThrowsAsync<DomainException>(
            () => Handler(payments).Handle(new(order.Id, _userId), default));

        Assert.Null(payments.LastRequest);
    }

    [Fact]
    public async Task Unknown_order_is_not_found()
        => await Assert.ThrowsAsync<NotFoundException>(() =>
            Handler(new FakePayments(new PaymentResult(true, "TX", null)))
                .Handle(new(Guid.NewGuid(), _userId), default));

    // ---- fakes ----

    private sealed class FakePayments : IPaymentClient
    {
        private readonly PaymentResult? _result;
        private readonly Exception? _error;
        public PaymentRequest? LastRequest { get; private set; }

        public FakePayments(PaymentResult result) => _result = result;
        public FakePayments(Exception error) => _error = error;

        public Task<PaymentResult> ProcessPaymentAsync(PaymentRequest request, CancellationToken ct = default)
        {
            LastRequest = request;
            return _error is null ? Task.FromResult(_result!) : Task.FromException<PaymentResult>(_error);
        }
    }

    private sealed class FakeOrders : IOrderRepository
    {
        public List<Order> Items { get; } = new();
        public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(o => o.Id == id));
        public Task<IReadOnlyList<Order>> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Order>>(Items.Where(o => o.UserId == userId).ToList());
        public Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Order>>(Items);
        public Task AddAsync(Order order, CancellationToken ct = default) { Items.Add(order); return Task.CompletedTask; }
    }

    private sealed class FakeProducts : IProductRepository
    {
        public List<Product> Items { get; } = new();
        public Task<Product?> GetByIdAsync(Guid id, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(p => p.Id == id));
        public Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Product>>(Items);
        public Task AddAsync(Product entity, CancellationToken ct = default) { Items.Add(entity); return Task.CompletedTask; }
        public Task UpdateAsync(Product entity, CancellationToken ct = default) => Task.CompletedTask;
        public Task DeleteAsync(Product entity, CancellationToken ct = default) { Items.Remove(entity); return Task.CompletedTask; }
        public Task<Product?> GetByNameAsync(string name, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(p => p.Name == name));
        public Task<IReadOnlyList<Product>> GetActiveProductsAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Product>>(Items.Where(p => p.IsActive).ToList());
        public Task<bool> ExistsAsync(string name, CancellationToken ct = default)
            => Task.FromResult(Items.Any(p => p.Name == name));
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int Saves { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken ct = default) { Saves++; return Task.FromResult(1); }
    }
}
