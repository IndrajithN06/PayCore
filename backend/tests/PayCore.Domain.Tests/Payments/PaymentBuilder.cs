using PayCore.Domain.Payments;

namespace PayCore.Domain.Tests.Payments;

/// <summary>Builds payments in a given status, using only the public methods.</summary>
internal static class PaymentBuilder
{
    public const long Amount = 2_000_00; // ₹2,000.00 in paise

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
                payment.Capture(Amount);
                break;
            case PaymentStatus.PartiallyRefunded:
                payment.Authorize();
                payment.Capture(Amount);
                payment.Refund(500_00);
                break;
            case PaymentStatus.Refunded:
                payment.Authorize();
                payment.Capture(Amount);
                payment.Refund(Amount);
                break;
            case PaymentStatus.Voided:
                payment.Authorize();
                payment.Void();
                break;
            case PaymentStatus.Failed:
                payment.Fail("declined by bank");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status));
        }

        return payment;
    }
}
