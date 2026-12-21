using PaymentService.Domain.Entities;
using PaymentService.Domain.Enums;
using PaymentService.Domain.Exceptions;
using PaymentService.Domain.ValueObjects;

namespace PaymentService.UnitTests;

public class PaymentTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(30_000)]
    [InlineData(99_999.99)]
    public void Ars_payments_under_the_limit_are_approved(decimal amount)
    {
        var payment = Payment.Process(Guid.NewGuid(), Money.Create(amount, "ARS"));

        Assert.Equal(PaymentStatus.Approved, payment.Status);
        Assert.Null(payment.Reason);
    }

    [Theory]
    [InlineData(100_000)]
    [InlineData(900_000)]
    public void Payments_at_or_over_the_limit_are_rejected_with_reason(decimal amount)
    {
        var payment = Payment.Process(Guid.NewGuid(), Money.Create(amount, "ARS"));

        Assert.Equal(PaymentStatus.Rejected, payment.Status);
        Assert.Contains("límite", payment.Reason);
    }

    [Fact]
    public void Foreign_currency_is_rejected()
    {
        var payment = Payment.Process(Guid.NewGuid(), Money.Create(10m, "USD"));
        Assert.Equal(PaymentStatus.Rejected, payment.Status);
    }

    [Fact]
    public void Every_payment_gets_a_transaction_id()
    {
        var a = Payment.Process(Guid.NewGuid(), Money.Create(10m, "ARS"));
        var b = Payment.Process(Guid.NewGuid(), Money.Create(200_000m, "ARS"));

        Assert.Matches("^TX-[0-9A-F]{8}$", a.TransactionId);
        Assert.Matches("^TX-[0-9A-F]{8}$", b.TransactionId);
        Assert.NotEqual(a.TransactionId, b.TransactionId);
    }

    [Fact]
    public void Missing_order_or_zero_amount_is_invalid()
    {
        Assert.Throws<DomainException>(() => Payment.Process(Guid.Empty, Money.Create(10m, "ARS")));
        Assert.Throws<DomainException>(() => Payment.Process(Guid.NewGuid(), Money.Create(0m, "ARS")));
    }
}
