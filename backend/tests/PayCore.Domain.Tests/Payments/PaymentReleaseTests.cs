using PayCore.Domain.Payments;
using static PayCore.Domain.Tests.Payments.PaymentBuilder;

namespace PayCore.Domain.Tests.Payments;

public class PaymentReleaseTests
{
    private const long Captured = 1_200_00;
    private const long Remainder = 800_00;

    private static Payment PartiallyCaptured()
    {
        var payment = In(PaymentStatus.Authorized);
        Capture(payment, Captured);
        return payment;
    }

    /// <summary>Attempt A was refused and attempt B is pending.</summary>
    private static (Payment Payment, Guid A, Guid B) Retried()
    {
        var payment = PartiallyCaptured();
        var a = payment.ReleaseReference!.Value;
        payment.MarkReleaseFailed(a, "refused", At(3));
        var b = payment.StartNewReleaseAttempt(At(4));
        return (payment, a, b);
    }

    private static void AssertMoney(Payment payment, long captured, long released, long outstanding)
    {
        Assert.Equal(captured, payment.AmountCaptured);
        Assert.Equal(released, payment.AmountReleased);
        Assert.Equal(outstanding, payment.OutstandingAuthorization);
        Assert.Equal(payment.AmountAuthorized, captured + released + outstanding);
    }

    [Fact]
    public void Before_authorization_every_amount_is_zero()
    {
        var payment = New();

        AssertMoney(payment, 0, 0, 0);
        Assert.Equal(ReleaseStatus.None, payment.ReleaseStatus);
    }

    [Fact]
    public void Full_capture_leaves_nothing_to_release()
    {
        var payment = In(PaymentStatus.Captured);

        AssertMoney(payment, Amount, 0, 0);
        Assert.Equal(ReleaseStatus.None, payment.ReleaseStatus);
        Assert.Empty(payment.ReleaseAttempts);
    }

    [Fact]
    public void Partial_capture_starts_a_release_that_is_not_yet_released()
    {
        var payment = PartiallyCaptured();

        AssertMoney(payment, Captured, 0, Remainder);
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
        Assert.Equal(payment.ReleaseReference, payment.ReleaseReferenceToResend);
        Assert.Single(payment.ReleaseAttempts);
    }

    [Fact]
    public void Void_and_authorized_failure_wait_for_confirmation()
    {
        var voided = In(PaymentStatus.Voided);
        var failed = In(PaymentStatus.Authorized);
        failed.Fail("declined by bank", At(1));

        foreach (var payment in new[] { voided, failed })
        {
            AssertMoney(payment, 0, 0, Amount);
            Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);

            payment.ConfirmRelease(payment.ReleaseReference!.Value, Amount, At(3));

            AssertMoney(payment, 0, Amount, 0);
        }
    }

    [Fact]
    public void Failure_before_authorization_has_nothing_to_release()
    {
        var payment = In(PaymentStatus.Failed);

        Assert.Equal(ReleaseStatus.None, payment.ReleaseStatus);
    }

    [Fact]
    public void Confirmation_releases_the_remainder()
    {
        var payment = PartiallyCaptured();

        var result = payment.ConfirmRelease(payment.ReleaseReference!.Value, Remainder, At(3));

        Assert.Equal(ProviderResult.Applied, result);
        Assert.Equal(ReleaseStatus.Released, payment.ReleaseStatus);
        Assert.Equal(PaymentStatus.Captured, payment.Status);
        Assert.Null(payment.ReleaseReferenceToResend);
        AssertMoney(payment, Captured, Remainder, 0);
    }

    [Fact]
    public void Duplicate_confirmation_changes_nothing()
    {
        var payment = PartiallyCaptured();
        var reference = payment.ReleaseReference!.Value;
        payment.ConfirmRelease(reference, Remainder, At(3));

        var result = payment.ConfirmRelease(reference, Remainder, At(4));

        Assert.Equal(ProviderResult.Duplicate, result);
        AssertMoney(payment, Captured, Remainder, 0);
    }

    [Theory]
    [InlineData(700_00)]
    [InlineData(Remainder + 1)]
    public void Wrong_release_amount_throws_and_changes_nothing(long amount)
    {
        var payment = PartiallyCaptured();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => payment.ConfirmRelease(payment.ReleaseReference!.Value, amount, At(3)));

        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
        AssertMoney(payment, Captured, 0, Remainder);
    }

    [Fact]
    public void Unknown_reference_is_ignored()
    {
        var payment = PartiallyCaptured();

        Assert.Equal(ProviderResult.Ignored, payment.ConfirmRelease(Guid.NewGuid(), Remainder, At(3)));
        Assert.Equal(ProviderResult.Ignored, payment.MarkReleaseFailed(Guid.NewGuid(), "refused", At(3)));
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
    }

    [Fact]
    public void Refusal_keeps_the_money_outstanding_and_a_repeat_changes_nothing()
    {
        var payment = PartiallyCaptured();
        var reference = payment.ReleaseReference!.Value;

        Assert.Equal(ProviderResult.Applied, payment.MarkReleaseFailed(reference, "refused", At(3)));
        Assert.Equal(ProviderResult.Duplicate, payment.MarkReleaseFailed(reference, "again", At(4)));

        Assert.Equal(ReleaseStatus.Failed, payment.ReleaseStatus);
        Assert.Equal("refused", payment.ReleaseFailureReason);
        Assert.Null(payment.ReleaseReferenceToResend);
        AssertMoney(payment, Captured, 0, Remainder);
    }

    [Fact]
    public void Refusal_requires_a_reason()
    {
        var payment = PartiallyCaptured();

        Assert.Throws<ArgumentException>(
            () => payment.MarkReleaseFailed(payment.ReleaseReference!.Value, " ", At(3)));
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
    }

    [Fact]
    public void Timeout_keeps_the_release_pending_under_the_same_reference()
    {
        var payment = PartiallyCaptured();
        var reference = payment.ReleaseReference!.Value;

        var result = payment.RecordReleaseTimeout(reference, At(3));

        Assert.Equal(ProviderResult.Applied, result);
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
        Assert.Equal(reference, payment.ReleaseReferenceToResend);
        Assert.Equal(At(3), payment.ReleaseAttempts[0].LastTimedOutAt);
        AssertMoney(payment, Captured, 0, Remainder);
    }

    [Fact]
    public void New_attempt_after_a_refusal_gets_a_new_reference()
    {
        var (payment, a, b) = Retried();

        Assert.NotEqual(a, b);
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
        Assert.Equal(b, payment.ReleaseReferenceToResend);
        Assert.Null(payment.ReleaseFailureReason);
        Assert.Equal(2, payment.ReleaseAttempts.Count);
    }

    [Fact]
    public void Asking_for_a_new_attempt_while_pending_adds_nothing()
    {
        var (payment, _, b) = Retried();

        Assert.Equal(b, payment.StartNewReleaseAttempt(At(5)));
        Assert.Equal(2, payment.ReleaseAttempts.Count);
    }

    [Fact]
    public void New_attempt_is_refused_when_nothing_is_owed_or_it_is_released()
    {
        var nothingOwed = In(PaymentStatus.Captured);
        var released = PartiallyCaptured();
        released.ConfirmRelease(released.ReleaseReference!.Value, Remainder, At(3));

        Assert.Throws<InvalidReleaseTransitionException>(() => nothingOwed.StartNewReleaseAttempt(At(5)));
        Assert.Throws<InvalidReleaseTransitionException>(() => released.StartNewReleaseAttempt(At(5)));
    }

    [Fact]
    public void Release_reports_are_rejected_when_no_release_exists()
    {
        var payment = In(PaymentStatus.Captured);

        Assert.Throws<InvalidReleaseTransitionException>(
            () => payment.ConfirmRelease(Guid.NewGuid(), 1, At(3)));
        Assert.Throws<InvalidReleaseTransitionException>(
            () => payment.MarkReleaseFailed(Guid.NewGuid(), "refused", At(3)));
        Assert.Throws<InvalidReleaseTransitionException>(
            () => payment.RecordReleaseTimeout(Guid.NewGuid(), At(3)));
    }

    [Fact]
    public void Old_refusal_does_not_touch_the_newer_attempt()
    {
        var (payment, a, b) = Retried();

        var result = payment.MarkReleaseFailed(a, "refused", At(5));

        Assert.Equal(ProviderResult.Duplicate, result);
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
        Assert.Equal(b, payment.ReleaseReference);
    }

    [Fact]
    public void Late_success_from_A_releases_and_stops_resends_of_B()
    {
        var (payment, a, _) = Retried();

        var result = payment.ConfirmRelease(a, Remainder, At(5));

        Assert.Equal(ProviderResult.NeedsReconciliation, result);
        Assert.Equal(ReleaseStatus.Released, payment.ReleaseStatus);
        Assert.Null(payment.ReleaseReferenceToResend);
        Assert.Equal(AttemptStatus.Succeeded, payment.ReleaseAttempts[0].Status);
        Assert.Equal(At(5), payment.ReleaseAttempts[0].ContradictedAt);
        Assert.Equal(AttemptStatus.Pending, payment.ReleaseAttempts[1].Status);
        AssertMoney(payment, Captured, Remainder, 0);
    }

    [Fact]
    public void Success_from_B_after_A_is_recorded_but_counted_once()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmRelease(a, Remainder, At(5));

        var result = payment.ConfirmRelease(b, Remainder, At(6));

        Assert.Equal(ProviderResult.Duplicate, result);
        Assert.Equal(AttemptStatus.Succeeded, payment.ReleaseAttempts[1].Status);
        AssertMoney(payment, Captured, Remainder, 0);
    }

    [Fact]
    public void Success_from_A_after_B_is_counted_once_and_flagged()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmRelease(b, Remainder, At(5));

        var result = payment.ConfirmRelease(a, Remainder, At(6));

        Assert.Equal(ProviderResult.NeedsReconciliation, result);
        AssertMoney(payment, Captured, Remainder, 0);
    }

    [Fact]
    public void Refusal_of_B_after_A_succeeded_is_recorded_and_stays_Released()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmRelease(a, Remainder, At(5));

        var result = payment.MarkReleaseFailed(b, "nothing to release", At(6));

        Assert.Equal(ProviderResult.Ignored, result);
        Assert.Equal(ReleaseStatus.Released, payment.ReleaseStatus);
        Assert.Equal(AttemptStatus.Rejected, payment.ReleaseAttempts[1].Status);
    }

    [Fact]
    public void Timeout_of_B_after_A_succeeded_only_notes_the_time()
    {
        var (payment, a, b) = Retried();
        payment.ConfirmRelease(a, Remainder, At(5));

        payment.RecordReleaseTimeout(b, At(6));

        Assert.Equal(ReleaseStatus.Released, payment.ReleaseStatus);
        Assert.Equal(At(6), payment.ReleaseAttempts[1].LastTimedOutAt);
        Assert.Null(payment.ReleaseReferenceToResend);
    }

    [Fact]
    public void Success_then_refusal_of_one_attempt_stays_Released_and_is_flagged()
    {
        var payment = PartiallyCaptured();
        var reference = payment.ReleaseReference!.Value;
        payment.ConfirmRelease(reference, Remainder, At(3));

        var result = payment.MarkReleaseFailed(reference, "refused", At(4));

        Assert.Equal(ProviderResult.NeedsReconciliation, result);
        Assert.Equal(ReleaseStatus.Released, payment.ReleaseStatus);
        Assert.Equal(AttemptStatus.Succeeded, payment.ReleaseAttempts[0].Status);
        Assert.Equal(At(4), payment.ReleaseAttempts[0].ContradictedAt);
    }

    [Fact]
    public void Refunds_work_while_the_release_is_pending()
    {
        var payment = PartiallyCaptured();

        payment.Refund(500_00);
        payment.Refund(700_00);

        Assert.Equal(PaymentStatus.Refunded, payment.Status);
        Assert.Equal(ReleaseStatus.Pending, payment.ReleaseStatus);
        AssertMoney(payment, Captured, 0, Remainder);
    }

    [Fact]
    public void Redelivered_old_refusal_after_late_success_is_a_duplicate()
    {
        var (payment, a, _) = Retried();
        payment.ConfirmRelease(a, Remainder, At(5));

        Assert.Equal(ProviderResult.Duplicate, payment.MarkReleaseFailed(a, "refused", At(6)));
        Assert.Equal(At(5), payment.ReleaseAttempts[0].ContradictedAt);
    }
}
