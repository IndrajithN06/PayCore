namespace PayCore.Domain.Payments;

// Getting out of CaptureNeedsReconciliation. Only the provider integration
// should call these; no merchant endpoint should expose them.
public partial class Payment
{
    private readonly List<ProviderLookup> _captureLookups = [];

    /// <summary>The lookups that resolved a reconciliation, kept for audit.</summary>
    public IReadOnlyList<ProviderLookup> CaptureLookups => _captureLookups.AsReadOnly();

    /// <summary>
    /// Records a full reversal the provider has confirmed. Not a merchant refund,
    /// so <see cref="AmountRefunded"/> is unchanged.
    /// </summary>
    public ProviderResult RecordCaptureReversal(Guid reference, string providerReversalReference, DateTimeOffset at)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerReversalReference);

        var attempt = FindCapture(reference);
        if (attempt is null)
        {
            return ProviderResult.Ignored;
        }

        if (attempt.ReversedAt is not null)
        {
            if (providerReversalReference == attempt.ReversalReference
                || providerReversalReference == attempt.ConflictingReversalReference)
            {
                return ProviderResult.Duplicate;
            }

            attempt.ConflictingReversalReference = providerReversalReference;
            return FlagCapture(attempt, at);
        }

        if (!CaptureNeedsReconciliation || attempt.Status != AttemptStatus.Succeeded)
        {
            throw new InvalidPaymentTransitionException(Status, nameof(RecordCaptureReversal));
        }

        attempt.ReversedAt = at;
        attempt.ReversalReference = providerReversalReference;
        LastCaptureEventAt = at;
        return ProviderResult.Applied;
    }

    /// <summary>
    /// Ends a reconciliation. <paramref name="capturedReference"/> is the one
    /// attempt whose money we keep, or null if no money was kept at all.
    /// </summary>
    public void ReconcileCapture(Guid? capturedReference, ProviderLookup lookup, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentException.ThrowIfNullOrWhiteSpace(lookup.LookupReference);

        if (!CaptureNeedsReconciliation || _captureAttempts.Any(a => a.Status == AttemptStatus.Pending))
        {
            throw new InvalidPaymentTransitionException(Status, nameof(ReconcileCapture));
        }

        // An older lookup might not include the latest event.
        if (lookup.CheckedAt <= LastCaptureEventAt || lookup.CheckedAt > at)
        {
            throw new ArgumentException("Lookup must be newer than the latest capture event.", nameof(lookup));
        }

        if (lookup.NetCapturedAmount != UnreversedCapturedAmount)
        {
            throw new ArgumentException(
                "Lookup amount does not match the captures that are not reversed.", nameof(lookup));
        }

        var alreadyCaptured = Status is PaymentStatus.Captured
            or PaymentStatus.PartiallyRefunded
            or PaymentStatus.Refunded;

        if (capturedReference is null)
        {
            if (alreadyCaptured || lookup.NetCapturedAmount != 0)
            {
                throw new InvalidPaymentTransitionException(Status, nameof(ReconcileCapture));
            }
        }
        else
        {
            var attempt = FindCapture(capturedReference.Value);
            if (attempt is not { Status: AttemptStatus.Succeeded, ReversedAt: null }
                || attempt.CapturedAmount != lookup.NetCapturedAmount)
            {
                throw new ArgumentException(
                    "That attempt does not account for the captured amount.", nameof(capturedReference));
            }

            if (alreadyCaptured)
            {
                if (attempt.CapturedAmount != AmountCaptured)
                {
                    throw new InvalidPaymentTransitionException(Status, nameof(ReconcileCapture));
                }
            }
            else
            {
                if (Status != PaymentStatus.Authorized || attempt.CapturedAmount > AmountAuthorized)
                {
                    throw new InvalidPaymentTransitionException(Status, nameof(ReconcileCapture));
                }

                AcceptCapture(attempt.CapturedAmount, at);
            }
        }

        _captureLookups.Add(lookup);
        CaptureNeedsReconciliation = false;
    }
}
