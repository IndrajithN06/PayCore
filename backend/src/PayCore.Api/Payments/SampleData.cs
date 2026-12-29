using PayCore.Domain.Payments;

namespace PayCore.Api.Payments;

/// <summary>
/// Made-up payments for local development. Each one reaches its state through
/// the domain's own methods, so it can only be a state the domain allows.
/// </summary>
public static class SampleData
{
    private const long Full = 2_000_00; // ₹2,000.00
    private const long Part = 1_200_00; // ₹1,200.00

    public static IReadOnlyList<Payment> Build(TimeProvider time)
    {
        var payments = new List<Payment>();
        // Whole seconds, so the database keeps the times exactly.
        var now = DateTimeOffset.FromUnixTimeSeconds(time.GetUtcNow().ToUnixTimeSeconds());
        var hoursAgo = 0;

        Payment New() => Payment.Create(Guid.NewGuid(), Full, "INR", now.AddHours(-++hoursAgo));

        Payment Authorized()
        {
            var payment = New();
            payment.Authorize();
            return payment;
        }

        Payment Captured(long amount)
        {
            var payment = Authorized();
            var at = payment.CreatedAt;
            var reference = payment.StartCapture(amount, at.AddMinutes(1));
            payment.ConfirmCapture(reference, amount, at.AddMinutes(2));
            return payment;
        }

        payments.Add(New());
        payments.Add(Authorized());

        var capturePending = Authorized();
        capturePending.StartCapture(Part, capturePending.CreatedAt.AddMinutes(1));
        payments.Add(capturePending);

        payments.Add(Captured(Full));
        payments.Add(Captured(Part)); // release still pending

        var released = Captured(Part);
        released.ConfirmRelease(released.ReleaseReference!.Value, Full - Part, released.CreatedAt.AddMinutes(3));
        payments.Add(released);

        var releaseFailed = Captured(Part);
        releaseFailed.MarkReleaseFailed(
            releaseFailed.ReleaseReference!.Value, "Provider refused the release.", releaseFailed.CreatedAt.AddMinutes(3));
        payments.Add(releaseFailed);

        var partlyRefunded = Captured(Full);
        partlyRefunded.Refund(500_00);
        payments.Add(partlyRefunded);

        var refunded = Captured(Full);
        refunded.Refund(Full);
        payments.Add(refunded);

        var voided = Authorized();
        voided.Void(voided.CreatedAt.AddMinutes(1));
        payments.Add(voided);

        var failed = New();
        failed.Fail("Card declined.", failed.CreatedAt.AddMinutes(1));
        payments.Add(failed);

        // A capture reported as refused, then as successful: needs reconciliation.
        var disputed = Authorized();
        var attempt = disputed.StartCapture(Part, disputed.CreatedAt.AddMinutes(1));
        disputed.RejectCapture(attempt, disputed.CreatedAt.AddMinutes(2));
        disputed.ConfirmCapture(attempt, Part, disputed.CreatedAt.AddMinutes(3));
        payments.Add(disputed);

        return payments;
    }
}
