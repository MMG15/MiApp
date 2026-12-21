using MiApp.Domain.Entities;
using MiApp.Domain.Enums;
using MiApp.Domain.Exceptions;
using MiApp.Domain.ValueObjects;

namespace MiApp.UnitTests;

public class OrderTests
{
    private static Order NewOrderWithItem(decimal price = 15_000m, int qty = 2)
    {
        var order = Order.Create(Guid.NewGuid());
        order.AddItem(Guid.NewGuid(), qty, price);
        return order;
    }

    [Fact]
    public void New_order_is_pending_and_total_sums_items()
    {
        var order = Order.Create(Guid.NewGuid());
        order.AddItem(Guid.NewGuid(), 2, 15_000m);
        order.AddItem(Guid.NewGuid(), 1, 500m);

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(30_500m, order.Total.Amount);
        Assert.Equal("ARS", order.Total.Currency);
    }

    [Fact]
    public void Order_requires_a_user()
        => Assert.Throws<DomainException>(() => Order.Create(Guid.Empty));

    [Fact]
    public void Empty_order_cannot_be_paid()
        => Assert.Throws<DomainException>(() => Order.Create(Guid.NewGuid()).EnsureCanBePaid());

    [Fact]
    public void Mark_as_paid_stores_transaction()
    {
        var order = NewOrderWithItem();
        order.MarkAsPaid("TX-12345678");

        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal("TX-12345678", order.TransactionId);
        Assert.NotNull(order.PaymentProcessedAt);
    }

    [Fact]
    public void Paid_order_cannot_be_paid_again_or_changed()
    {
        var order = NewOrderWithItem();
        order.MarkAsPaid("TX-1");

        Assert.Throws<DomainException>(() => order.MarkAsPaid("TX-2"));
        Assert.Throws<DomainException>(() => order.MarkPaymentRejected("TX-3"));
        Assert.Throws<DomainException>(() => order.AddItem(Guid.NewGuid(), 1, 10m));
    }

    [Fact]
    public void Approved_payment_needs_a_transaction_id()
        => Assert.Throws<DomainException>(() => NewOrderWithItem().MarkAsPaid(" "));

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    [InlineData(-1, 10)]
    public void Items_need_positive_quantity_and_price(int qty, decimal price)
        => Assert.Throws<DomainException>(() => Order.Create(Guid.NewGuid()).AddItem(Guid.NewGuid(), qty, price));
}

public class ProductTests
{
    [Fact]
    public void Remove_stock_fails_when_not_enough()
    {
        var product = Product.Create("Mouse", "Optical", 15_000m, 3);
        Assert.Throws<InsufficientStockException>(() => product.RemoveStock(4));
        Assert.Equal(3, product.Stock);
    }

    [Fact]
    public void Inactive_product_cannot_be_sold()
    {
        var product = Product.Create("Mouse", "Optical", 15_000m, 3);
        product.Deactivate();
        Assert.Throws<DomainException>(() => product.RemoveStock(1));
    }

    [Fact]
    public void Stock_goes_down_and_back_up()
    {
        var product = Product.Create("Mouse", "Optical", 15_000m, 10);
        product.RemoveStock(4);
        product.AddStock(4);
        Assert.Equal(10, product.Stock);
    }

    [Theory]
    [InlineData("", 10, 1)]
    [InlineData("Mouse", 0, 1)]
    [InlineData("Mouse", 10, -1)]
    public void Invalid_products_are_rejected(string name, decimal price, int stock)
        => Assert.Throws<DomainException>(() => Product.Create(name, "", price, stock));
}

public class ValueObjectTests
{
    [Fact]
    public void Money_is_compared_by_value()
        => Assert.Equal(Money.Create(100m, "ars"), Money.Create(100m, "ARS"));

    [Fact]
    public void Money_cannot_mix_currencies()
        => Assert.Throws<DomainException>(() => Money.Create(1m, "ARS").Add(Money.Create(1m, "USD")));

    [Fact]
    public void Money_cannot_be_negative()
        => Assert.Throws<DomainException>(() => Money.Create(-1m));

    [Fact]
    public void Email_is_normalized()
        => Assert.Equal("ana@mail.com", Email.Create("  Ana@Mail.com ").Value);

    [Fact]
    public void Email_requires_at_sign()
        => Assert.Throws<DomainException>(() => Email.Create("not-an-email"));
}
