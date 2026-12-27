using PayCore.Domain.Payments;
using static PayCore.Domain.Payments.PaymentStatus;

namespace PayCore.Domain.Tests.Payments;

public class PaymentTransitionTests
{
    [Fact]
    public void Authorize_moves_Created_to_Authorized()
    {
        var payment = PaymentBuilder.In(Created);

        payment.Authorize();

        Assert.Equal(Authorized, payment.Status);
    }

    [Fact]
    public void Void_moves_Authorized_to_Voided()
    {
        var payment = PaymentBuilder.In(Authorized);

        payment.Void(PaymentBuilder.At(1));

        Assert.Equal(Voided, payment.Status);
    }

    [Theory]
    [InlineData(Created)]
    [InlineData(Authorized)]
    public void Fail_moves_to_Failed_and_keeps_the_reason(PaymentStatus from)
    {
        var payment = PaymentBuilder.In(from);

        payment.Fail("insufficient funds", PaymentBuilder.At(1));

        Assert.Equal(Failed, payment.Status);
        Assert.Equal("insufficient funds", payment.FailureReason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Fail_requires_a_reason(string reason)
    {
        var payment = PaymentBuilder.In(Created);

        Assert.Throws<ArgumentException>(() => payment.Fail(reason, PaymentBuilder.At(1)));
        Assert.Equal(Created, payment.Status);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1_200_00)]
    [InlineData(PaymentBuilder.Amount)]
    public void Capture_takes_all_or_part_of_the_authorized_amount(long amount)
    {
        var payment = PaymentBuilder.In(Authorized);

        PaymentBuilder.Capture(payment, amount);

        Assert.Equal(Captured, payment.Status);
        Assert.Equal(amount, payment.AmountCaptured);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(PaymentBuilder.Amount + 1)]
    public void Capture_rejects_an_invalid_amount(long amount)
    {
        var payment = PaymentBuilder.In(Authorized);

        Assert.Throws<ArgumentOutOfRangeException>(() => payment.StartCapture(amount, PaymentBuilder.At(1)));
        Assert.Equal(Authorized, payment.Status);
        Assert.Equal(0, payment.AmountCaptured);
    }

    [Fact]
    public void Refunding_part_moves_to_PartiallyRefunded()
    {
        var payment = PaymentBuilder.In(Captured);

        payment.Refund(500_00);

        Assert.Equal(PartiallyRefunded, payment.Status);
        Assert.Equal(500_00, payment.AmountRefunded);
    }

    [Fact]
    public void Refunding_everything_at_once_moves_to_Refunded()
    {
        var payment = PaymentBuilder.In(Captured);

        payment.Refund(PaymentBuilder.Amount);

        Assert.Equal(Refunded, payment.Status);
        Assert.Equal(PaymentBuilder.Amount, payment.AmountRefunded);
    }

    [Fact]
    public void Several_refunds_add_up_and_end_in_Refunded()
    {
        var payment = PaymentBuilder.In(Captured);

        payment.Refund(600_00);
        payment.Refund(600_00);
        Assert.Equal(PartiallyRefunded, payment.Status);

        payment.Refund(800_00);
        Assert.Equal(Refunded, payment.Status);
        Assert.Equal(PaymentBuilder.Amount, payment.AmountRefunded);
    }

    [Fact]
    public void Refund_limit_is_the_captured_amount_not_the_authorized_amount()
    {
        var payment = PaymentBuilder.In(Authorized);
        PaymentBuilder.Capture(payment, 1_200_00);

        Assert.Throws<ArgumentOutOfRangeException>(() => payment.Refund(1_200_00 + 1));

        payment.Refund(1_200_00);
        Assert.Equal(Refunded, payment.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1_500_00 + 1)]
    [InlineData(long.MaxValue)]
    public void Refund_rejects_an_invalid_amount(long amount)
    {
        var payment = PaymentBuilder.In(PartiallyRefunded); // ₹500 of ₹2,000 already refunded

        Assert.Throws<ArgumentOutOfRangeException>(() => payment.Refund(amount));
        Assert.Equal(PartiallyRefunded, payment.Status);
        Assert.Equal(500_00, payment.AmountRefunded);
    }

    public static TheoryData<PaymentStatus, string> ForbiddenMoves()
    {
        var allowed = new HashSet<(PaymentStatus, string)>
        {
            (Created, "Authorize"), (Created, "Fail"),
            (Authorized, "StartCapture"), (Authorized, "Void"), (Authorized, "Fail"),
            (Captured, "Refund"),
            (PartiallyRefunded, "Refund")
        };

        var data = new TheoryData<PaymentStatus, string>();

        foreach (var status in Enum.GetValues<PaymentStatus>())
        {
            foreach (var action in new[] { "Authorize", "StartCapture", "Void", "Fail", "Refund" })
            {
                if (!allowed.Contains((status, action)))
                {
                    data.Add(status, action);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ForbiddenMoves))]
    public void Forbidden_move_throws_and_changes_nothing(PaymentStatus from, string action)
    {
        var payment = PaymentBuilder.In(from);
        var before = Snapshot(payment);

        Assert.Throws<InvalidPaymentTransitionException>(() => Perform(payment, action));

        Assert.Equal(before, Snapshot(payment));
    }

    private static void Perform(Payment payment, string action)
    {
        switch (action)
        {
            case "Authorize": payment.Authorize(); break;
            case "StartCapture": payment.StartCapture(100, PaymentBuilder.At(9)); break;
            case "Void": payment.Void(PaymentBuilder.At(9)); break;
            case "Fail": payment.Fail("declined by bank", PaymentBuilder.At(9)); break;
            case "Refund": payment.Refund(100); break;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private static (PaymentStatus, long, long, string?) Snapshot(Payment payment) =>
        (payment.Status, payment.AmountCaptured, payment.AmountRefunded, payment.FailureReason);
}
