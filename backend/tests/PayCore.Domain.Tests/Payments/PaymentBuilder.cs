using PayCore.Domain.Payments;

namespace PayCore.Domain.Tests.Payments;

/// <summary>Builds payments in a given status, using only the public methods.</summary>
internal static class PaymentBuilder
{
    public const long Amount = 2_000_00; // ₹2,000.00 in paise

    /// <summary>A test time, a number of minutes after a fixed start.</summary>
    public static DateTimeOffset At(int minute) => DateTimeOffset.UnixEpoch.AddMinutes(minute);

    /// <summary>Both capture steps, with the provider agreeing.</summary>
    public static void Capture(Payment payment, long amount)
    {
        var reference = payment.StartCapture(amount, At(1));
        payment.ConfirmCapture(reference, amount, At(2));
    }

    public static Payment New() =>
        Payment.Create(Guid.NewGuid(), Amount, "INR", DateTimeOffset.UnixEpoch);

    public static Payment In(PaymentStatus status)
    {
        var payment = New();

        switch (status)
        {
            case PaymentStatus.Created:
                break;
            case PaymentStatus.Authorized:
                payment.Authorize();
                break;
            case PaymentStatus.Captured:
                payment.Authorize();
                Capture(payment, Amount);
                break;
            case PaymentStatus.PartiallyRefunded:
                payment.Authorize();
                Capture(payment, Amount);
                payment.Refund(500_00);
                break;
            case PaymentStatus.Refunded:
                payment.Authorize();
                Capture(payment, Amount);
                payment.Refund(Amount);
                break;
            case PaymentStatus.Voided:
                payment.Authorize();
                payment.Void(At(1));
                break;
            case PaymentStatus.Failed:
                payment.Fail("declined by bank", At(1));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status));
        }

        return payment;
    }
}
