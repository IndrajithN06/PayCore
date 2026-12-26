using PayCore.Domain.Payments;

namespace PayCore.Domain.Tests.Payments;

public class PaymentCreateTests
{
    [Fact]
    public void New_payment_starts_in_Created_with_nothing_captured_or_refunded()
    {
        var payment = PaymentBuilder.New();

        Assert.NotEqual(Guid.Empty, payment.Id);
        Assert.Equal(PaymentStatus.Created, payment.Status);
        Assert.Equal(PaymentBuilder.Amount, payment.Amount);
        Assert.Equal(0, payment.AmountCaptured);
        Assert.Equal(0, payment.AmountRefunded);
        Assert.Null(payment.FailureReason);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Amount_must_be_positive(long amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Payment.Create(Guid.NewGuid(), amount, "INR", DateTimeOffset.UnixEpoch));
    }

    [Theory]
    [InlineData("")]
    [InlineData("IN")]
    [InlineData("inr")]
    [InlineData("INRS")]
    [InlineData("I1R")]
    public void Currency_must_be_three_uppercase_letters(string currency)
    {
        Assert.Throws<ArgumentException>(
            () => Payment.Create(Guid.NewGuid(), 100, currency, DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void Order_id_is_required()
    {
        Assert.Throws<ArgumentException>(
            () => Payment.Create(Guid.Empty, 100, "INR", DateTimeOffset.UnixEpoch));
    }
}
