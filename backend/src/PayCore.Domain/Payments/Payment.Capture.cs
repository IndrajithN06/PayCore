namespace PayCore.Domain.Payments;

// Capture is two steps: record the attempt, then apply what the provider says.
// The caller saves the payment between the two, before calling the provider.
public partial class Payment
{
    private readonly List<CaptureAttempt> _captureAttempts = [];

    public IReadOnlyList<CaptureAttempt> CaptureAttempts => _captureAttempts.AsReadOnly();

    /// <summary>True when provider reports disagree. Blocks capture, Void and Fail.</summary>
    public bool CaptureNeedsReconciliation { get; private set; }

    public DateTimeOffset? LastCaptureEventAt { get; private set; }

    /// <summary>The latest capture attempt we issued.</summary>
    public Guid? CaptureReference => LatestIssuedCapture?.Reference;

    public long PendingCaptureAmount =>
        LatestIssuedCapture is { Status: AttemptStatus.Pending } attempt ? attempt.Amount : 0;

    /// <summary>The reference to send again after a timeout, or null if nothing may be sent.</summary>
    public Guid? CaptureReferenceToResend =>
        PendingCaptureAmount > 0 && !CaptureNeedsReconciliation ? CaptureReference : null;

    /// <summary>Money the provider says it took and has not reversed, over all attempts.</summary>
    public long UnreversedCapturedAmount =>
        _captureAttempts.Where(a => a.ReversedAt is null).Sum(a => a.CapturedAmount);

    private CaptureAttempt? LatestIssuedCapture => _captureAttempts.LastOrDefault(a => a.IssuedByUs);

    /// <summary>Records that a capture is about to be sent. One successful capture per payment.</summary>
    public Guid StartCapture(long amount, DateTimeOffset at)
    {
        EnsureStatus(nameof(StartCapture), PaymentStatus.Authorized);
        EnsureNoOpenCapture(nameof(StartCapture));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, AmountAuthorized);

        var attempt = new CaptureAttempt(Guid.CreateVersion7(), amount, issuedByUs: true, at);
        _captureAttempts.Add(attempt);
        LastCaptureEventAt = at;

        return attempt.Reference;
    }

    /// <summary>
    /// Applies a success report. It never throws because of the payment's state:
    /// money may have moved, so an unexpected report is recorded and flagged.
    /// </summary>
    public ProviderResult ConfirmCapture(Guid reference, long amount, DateTimeOffset at)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        var attempt = FindCapture(reference);
        if (attempt is null)
        {
            attempt = new CaptureAttempt(reference, amount, issuedByUs: false, startedAt: null);
            _captureAttempts.Add(attempt);
            MarkSucceeded(attempt, amount, at);
            return FlagCapture(attempt, at);
        }

        if (attempt.Status == AttemptStatus.Succeeded)
        {
            if (amount == attempt.CapturedAmount || amount == attempt.ConflictingAmount)
            {
                return ProviderResult.Duplicate;
            }

            attempt.ConflictingAmount = amount;
            return FlagCapture(attempt, at);
        }

        var contradicts = attempt.Status == AttemptStatus.Rejected || amount != attempt.Amount;
        MarkSucceeded(attempt, amount, at);

        if (contradicts)
        {
            return FlagCapture(attempt, at);
        }

        // Another report is already under dispute, so this money is noted, not accepted.
        if (CaptureNeedsReconciliation)
        {
            return ProviderResult.NeedsReconciliation;
        }

        AcceptCapture(amount, at);
        return ProviderResult.Applied;
    }

    /// <summary>Applies a definite refusal. Never call this for a timeout or "not found".</summary>
    public ProviderResult RejectCapture(Guid reference, DateTimeOffset at)
    {
        var attempt = FindCapture(reference);
        if (attempt is null)
        {
            return ProviderResult.Ignored;
        }

        if (attempt.RefusedAt is not null)
        {
            return ProviderResult.Duplicate;
        }

        attempt.RefusedAt = at;

        switch (attempt.Status)
        {
            case AttemptStatus.Succeeded:
                return FlagCapture(attempt, at);
            default:
                attempt.Status = AttemptStatus.Rejected;
                attempt.ResolvedAt = at;
                LastCaptureEventAt = at;
                return ProviderResult.Applied;
        }
    }

    private CaptureAttempt? FindCapture(Guid reference) =>
        _captureAttempts.FirstOrDefault(a => a.Reference == reference);

    private void MarkSucceeded(CaptureAttempt attempt, long amount, DateTimeOffset at)
    {
        attempt.Status = AttemptStatus.Succeeded;
        attempt.CapturedAmount = amount;
        attempt.ResolvedAt = at;
        LastCaptureEventAt = at;
    }

    private ProviderResult FlagCapture(CaptureAttempt attempt, DateTimeOffset at)
    {
        attempt.ContradictedAt = at;
        CaptureNeedsReconciliation = true;
        LastCaptureEventAt = at;
        return ProviderResult.NeedsReconciliation;
    }

    private void AcceptCapture(long amount, DateTimeOffset at)
    {
        AmountCaptured = amount;
        Status = PaymentStatus.Captured;

        if (amount < AmountAuthorized)
        {
            StartRelease(at);
        }
    }

    private void EnsureNoOpenCapture(string action)
    {
        if (PendingCaptureAmount > 0 || CaptureNeedsReconciliation)
        {
            throw new InvalidPaymentTransitionException(Status, action);
        }
    }
}
