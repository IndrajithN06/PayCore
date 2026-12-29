using PayCore.Domain.Payments;
using static PayCore.Domain.Tests.Payments.PaymentBuilder;

namespace PayCore.Domain.Tests.Payments;

public class PaymentCaptureTests
{
    private const long Part = 1_200_00;

    private static Payment Authorized() => In(PaymentStatus.Authorized);

    /// <summary>A was refused, B is pending.</summary>
    private static (Payment Payment, Guid A, Guid B) Retried()
    {
        var payment = Authorized();
        var a = payment.StartCapture(Part, At(1));
        payment.RejectCapture(a, At(2));
        var b = payment.StartCapture(Part, At(3));
        return (payment, a, b);
    }

    /// <summary>A was refused, then both A and B reported success.</summary>
    private static (Payment Payment, Guid A, Guid B) BothTookMoney()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmCapture(a, Part, At(4));
        payment.ConfirmCapture(b, Part, At(5));
        return (payment, a, b);
    }

    private static ProviderLookup Lookup(long netCaptured, int minute) => new("lookup-1", netCaptured, At(minute));

    private static void AssertBlocked(Payment payment)
    {
        Assert.True(payment.CaptureNeedsReconciliation);
        Assert.Null(payment.CaptureReferenceToResend);
        Assert.Throws<InvalidPaymentTransitionException>(() => payment.StartCapture(1, At(20)));
    }

    [Fact]
    public void Starting_a_capture_records_it_without_moving_money()
    {
        var payment = Authorized();

        var reference = payment.StartCapture(Part, At(1));

        Assert.Equal(PaymentStatus.Authorized, payment.Status);
        Assert.Equal(0, payment.AmountCaptured);
        Assert.Equal(Part, payment.PendingCaptureAmount);
        Assert.Equal(reference, payment.CaptureReferenceToResend);
    }

    [Fact]
    public void Unresolved_capture_blocks_capture_void_and_fail()
    {
        var payment = Authorized();
        payment.StartCapture(Part, At(1));

        Assert.Throws<InvalidPaymentTransitionException>(() => payment.StartCapture(1, At(2)));
        Assert.Throws<InvalidPaymentTransitionException>(() => payment.Void(At(2)));
        Assert.Throws<InvalidPaymentTransitionException>(() => payment.Fail("timeout", At(2)));
        Assert.Equal(PaymentStatus.Authorized, payment.Status);
    }

    [Fact]
    public void Refusal_allows_a_new_attempt_that_can_succeed()
    {
        var (payment, a, b) = Retried();

        var result = payment.ConfirmCapture(b, Part, At(4));

        Assert.NotEqual(a, b);
        Assert.Equal(ProviderResult.Applied, result);
        Assert.Equal(PaymentStatus.Captured, payment.Status);
        Assert.False(payment.CaptureNeedsReconciliation);
    }

    [Fact]
    public void Repeated_reports_change_nothing()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmCapture(b, Part, At(4));

        Assert.Equal(ProviderResult.Duplicate, payment.RejectCapture(a, At(5)));
        Assert.Equal(ProviderResult.Duplicate, payment.ConfirmCapture(b, Part, At(5)));
        Assert.Equal(Part, payment.UnreversedCapturedAmount);
        Assert.False(payment.CaptureNeedsReconciliation);
    }

    [Fact]
    public void Wrong_amount_success_is_recorded_and_flagged()
    {
        var payment = Authorized();
        var reference = payment.StartCapture(Part, At(1));

        var result = payment.ConfirmCapture(reference, 700_00, At(2));

        Assert.Equal(ProviderResult.NeedsReconciliation, result);
        Assert.Equal(PaymentStatus.Authorized, payment.Status);
        Assert.Equal(0, payment.AmountCaptured);
        Assert.Equal(700_00, payment.UnreversedCapturedAmount);
        AssertBlocked(payment);
    }

    [Fact]
    public void A_verified_different_amount_can_be_accepted()
    {
        var payment = Authorized();
        var reference = payment.StartCapture(Part, At(1));
        payment.ConfirmCapture(reference, 700_00, At(2));

        payment.ReconcileCapture(reference, Lookup(700_00, 3), At(4));

        Assert.Equal(700_00, payment.AmountCaptured);
        Assert.Equal(1_300_00, payment.OutstandingAuthorization);
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
    }

    [Fact]
    public void Conflicting_amount_for_a_succeeded_attempt_is_kept_and_flagged()
    {
        var payment = Authorized();
        var reference = payment.StartCapture(Part, At(1));
        payment.ConfirmCapture(reference, Part, At(2));

        var result = payment.ConfirmCapture(reference, 1_300_00, At(3));

        Assert.Equal(ProviderResult.NeedsReconciliation, result);
        Assert.Equal(1_300_00, payment.CaptureAttempts[0].ConflictingAmount);
        Assert.Equal(Part, payment.AmountCaptured);
    }

    [Fact]
    public void Unknown_reference_success_is_recorded_and_blocks()
    {
        var payment = Authorized();

        var result = payment.ConfirmCapture(Guid.NewGuid(), Part, At(1));

        Assert.Equal(ProviderResult.NeedsReconciliation, result);
        Assert.False(Assert.Single(payment.CaptureAttempts).IssuedByUs);
        Assert.Equal(Part, payment.UnreversedCapturedAmount);
        AssertBlocked(payment);
    }

    [Fact]
    public void Unknown_reference_refusal_is_ignored()
    {
        Assert.Equal(ProviderResult.Ignored, Authorized().RejectCapture(Guid.NewGuid(), At(1)));
    }

    [Fact]
    public void Late_success_blocks_even_with_no_other_attempt()
    {
        var payment = Authorized();
        var a = payment.StartCapture(Part, At(1));
        payment.RejectCapture(a, At(2));

        payment.ConfirmCapture(a, Part, At(3));

        AssertBlocked(payment);
        Assert.Throws<InvalidPaymentTransitionException>(() => payment.Void(At(4)));
        Assert.Throws<InvalidPaymentTransitionException>(() => payment.Fail("x", At(4)));
    }

    [Fact]
    public void Success_of_B_while_flagged_is_recorded_but_not_accepted()
    {
        var (payment, _, _) = BothTookMoney();

        Assert.Equal(PaymentStatus.Authorized, payment.Status);
        Assert.Equal(0, payment.AmountCaptured);
        Assert.Equal(2 * Part, payment.UnreversedCapturedAmount);
        Assert.All(payment.CaptureAttempts, a => Assert.Equal(AttemptStatus.Succeeded, a.Status));
        AssertBlocked(payment);
    }

    [Fact]
    public void Refusal_of_B_while_flagged_is_recorded()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmCapture(a, Part, At(4));

        Assert.Equal(ProviderResult.Applied, payment.RejectCapture(b, At(5)));
        AssertBlocked(payment);
    }

    [Fact]
    public void Late_success_after_B_captured_is_flagged_and_keeps_both()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmCapture(b, Part, At(4));

        var result = payment.ConfirmCapture(a, Part, At(5));

        Assert.Equal(ProviderResult.NeedsReconciliation, result);
        Assert.Equal(Part, payment.AmountCaptured);
        Assert.Equal(2 * Part, payment.UnreversedCapturedAmount);
        Assert.True(payment.CaptureNeedsReconciliation);
    }

    [Fact]
    public void Success_then_refusal_is_flagged_and_can_be_resolved_by_a_lookup()
    {
        var payment = Authorized();
        var reference = payment.StartCapture(Part, At(1));
        payment.ConfirmCapture(reference, Part, At(2));

        Assert.Equal(ProviderResult.NeedsReconciliation, payment.RejectCapture(reference, At(3)));
        payment.ReconcileCapture(reference, Lookup(Part, 4), At(5));

        Assert.False(payment.CaptureNeedsReconciliation);
        Assert.Equal(Part, payment.AmountCaptured);
        Assert.Single(payment.ReleaseAttempts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reversing_one_duplicate_lets_the_other_be_accepted(bool reverseA)
    {
        var (payment, a, b) = BothTookMoney();
        var (reversed, kept) = reverseA ? (a, b) : (b, a);
        Assert.Throws<ArgumentException>(() => payment.ReconcileCapture(kept, Lookup(2 * Part, 6), At(7)));

        Assert.Equal(ProviderResult.Applied, payment.RecordCaptureReversal(reversed, "rev-1", At(8)));
        payment.ReconcileCapture(kept, Lookup(Part, 9), At(10));

        Assert.False(payment.CaptureNeedsReconciliation);
        Assert.Equal(Part, payment.AmountCaptured);
        Assert.Equal(0, payment.AmountRefunded);
        Assert.Equal(2, payment.CaptureAttempts.Count);
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
        Assert.Single(payment.CaptureLookups);
    }

    [Fact]
    public void Repeated_reversal_is_duplicate_and_a_different_one_is_flagged()
    {
        var (payment, a, _) = BothTookMoney();
        payment.RecordCaptureReversal(a, "rev-1", At(6));

        Assert.Equal(ProviderResult.Duplicate, payment.RecordCaptureReversal(a, "rev-1", At(7)));
        Assert.Equal(ProviderResult.NeedsReconciliation, payment.RecordCaptureReversal(a, "rev-2", At(8)));
    }

    [Fact]
    public void Reversal_needs_a_flagged_payment_and_a_successful_attempt()
    {
        var captured = Authorized();
        var reference = captured.StartCapture(Part, At(1));
        captured.ConfirmCapture(reference, Part, At(2));
        var (flagged, a, b) = Retried();
        flagged.ConfirmCapture(a, Part, At(4));

        Assert.Throws<InvalidPaymentTransitionException>(
            () => captured.RecordCaptureReversal(reference, "rev-1", At(3)));
        Assert.Throws<InvalidPaymentTransitionException>(
            () => flagged.RecordCaptureReversal(b, "rev-1", At(5)));
        Assert.Equal(ProviderResult.Ignored, flagged.RecordCaptureReversal(Guid.NewGuid(), "rev-1", At(5)));
    }

    [Fact]
    public void Null_reconciliation_unblocks_once_everything_is_reversed()
    {
        var (payment, a, b) = BothTookMoney();
        payment.RecordCaptureReversal(a, "rev-1", At(6));
        payment.RecordCaptureReversal(b, "rev-2", At(7));

        payment.ReconcileCapture(null, Lookup(0, 8), At(9));

        Assert.False(payment.CaptureNeedsReconciliation);
        Assert.Equal(0, payment.AmountCaptured);
        payment.Void(At(10));
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
    }

    [Fact]
    public void Null_reconciliation_is_refused_while_money_is_unreversed()
    {
        var (payment, a, _) = BothTookMoney();
        payment.RecordCaptureReversal(a, "rev-1", At(6));

        Assert.Throws<ArgumentException>(() => payment.ReconcileCapture(null, Lookup(0, 7), At(8)));
        Assert.Throws<InvalidPaymentTransitionException>(
            () => payment.ReconcileCapture(null, Lookup(Part, 7), At(8)));
        AssertBlocked(payment);
    }

    [Fact]
    public void Null_reconciliation_is_refused_after_a_capture_was_accepted()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmCapture(b, Part, At(4));
        payment.ConfirmCapture(a, Part, At(5));
        payment.RecordCaptureReversal(a, "rev-1", At(6));
        payment.RecordCaptureReversal(b, "rev-2", At(7));

        Assert.Throws<InvalidPaymentTransitionException>(
            () => payment.ReconcileCapture(null, Lookup(0, 8), At(9)));
    }

    [Fact]
    public void Reconciliation_is_refused_while_an_attempt_is_pending_or_without_a_flag()
    {
        var (pending, a, _) = Retried();
        pending.ConfirmCapture(a, Part, At(4));

        Assert.Throws<InvalidPaymentTransitionException>(
            () => pending.ReconcileCapture(a, Lookup(Part, 5), At(6)));
        Assert.Throws<InvalidPaymentTransitionException>(
            () => Authorized().ReconcileCapture(null, Lookup(0, 5), At(6)));
    }

    [Theory]
    [InlineData(4)] // older than the latest capture event
    [InlineData(5)] // same moment as it
    [InlineData(10)] // later than the reconciliation itself
    public void Stale_or_future_lookup_is_refused(int checkedAt)
    {
        var (payment, a, b) = Retried();
        payment.ConfirmCapture(a, Part, At(4));
        payment.RejectCapture(b, At(5));

        Assert.Throws<ArgumentException>(
            () => payment.ReconcileCapture(a, Lookup(Part, checkedAt), At(9)));
        AssertBlocked(payment);
    }

    [Fact]
    public void Lookup_needs_a_reference_and_a_matching_amount()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmCapture(a, Part, At(4));
        payment.RejectCapture(b, At(5));

        Assert.Throws<ArgumentException>(
            () => payment.ReconcileCapture(a, new ProviderLookup(" ", Part, At(6)), At(7)));
        Assert.Throws<ArgumentException>(() => payment.ReconcileCapture(a, Lookup(0, 6), At(7)));
        Assert.Throws<ArgumentException>(() => payment.ReconcileCapture(b, Lookup(Part, 6), At(7)));
        AssertBlocked(payment);
    }

    [Fact]
    public void Money_reported_above_the_authorization_cannot_be_accepted()
    {
        var payment = Authorized();
        var reference = payment.StartCapture(Part, At(1));
        payment.ConfirmCapture(reference, Amount + 1, At(2));

        Assert.Throws<InvalidPaymentTransitionException>(
            () => payment.ReconcileCapture(reference, Lookup(Amount + 1, 3), At(4)));
    }

    [Fact]
    public void Redelivered_messages_do_not_block_again_after_reconciliation()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmCapture(a, Part, At(4));
        payment.ConfirmCapture(b, Part, At(5));
        payment.RecordCaptureReversal(b, "rev-1", At(6));
        payment.RecordCaptureReversal(b, "rev-2", At(7));
        payment.ConfirmCapture(a, 1_300_00, At(8));
        payment.ReconcileCapture(a, Lookup(Part, 9), At(10));

        Assert.Equal(ProviderResult.Duplicate, payment.RejectCapture(a, At(11)));
        Assert.Equal(ProviderResult.Duplicate, payment.RecordCaptureReversal(b, "rev-2", At(11)));
        Assert.Equal(ProviderResult.Duplicate, payment.ConfirmCapture(a, 1_300_00, At(11)));
        Assert.False(payment.CaptureNeedsReconciliation);
    }

    [Fact]
    public void Redelivered_refusal_after_success_is_only_flagged_once()
    {
        var payment = Authorized();
        var reference = payment.StartCapture(Part, At(1));
        payment.ConfirmCapture(reference, Part, At(2));
        payment.RejectCapture(reference, At(3));
        payment.ReconcileCapture(reference, Lookup(Part, 4), At(5));

        Assert.Equal(ProviderResult.Duplicate, payment.RejectCapture(reference, At(6)));
        Assert.False(payment.CaptureNeedsReconciliation);
    }
}
