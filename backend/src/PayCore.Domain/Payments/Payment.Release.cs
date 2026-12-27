namespace PayCore.Domain.Payments;

// Releasing the uncaptured hold is one operation per payment, tried one attempt at a time.
public partial class Payment
{
    private readonly List<ReleaseAttempt> _releaseAttempts = [];

    public IReadOnlyList<ReleaseAttempt> ReleaseAttempts => _releaseAttempts.AsReadOnly();

    public ReleaseStatus ReleaseStatus { get; private set; }

    public string? ReleaseFailureReason { get; private set; }

    /// <summary>The latest release attempt.</summary>
    public Guid? ReleaseReference => _releaseAttempts.LastOrDefault()?.Reference;

    /// <summary>The reference to send again after a timeout, or null if nothing may be sent.</summary>
    public Guid? ReleaseReferenceToResend =>
        ReleaseStatus == ReleaseStatus.Pending ? ReleaseReference : null;

    /// <summary>
    /// A success from any attempt we issued proves the hold is free, so an old
    /// attempt's late success counts.
    /// </summary>
    public ProviderResult ConfirmRelease(Guid reference, long amount, DateTimeOffset at)
    {
        EnsureReleaseExists(nameof(ConfirmRelease));

        var attempt = FindRelease(reference);
        if (attempt is null)
        {
            return ProviderResult.Ignored;
        }

        if (amount != AmountAuthorized - AmountCaptured)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount), amount, "Released amount must equal the uncaptured amount.");
        }

        if (attempt.Status == AttemptStatus.Succeeded)
        {
            return ProviderResult.Duplicate;
        }

        var contradicts = attempt.Status == AttemptStatus.Rejected;
        var alreadyReleased = ReleaseStatus == ReleaseStatus.Released;

        attempt.Status = AttemptStatus.Succeeded;
        attempt.ResolvedAt = at;
        ReleaseStatus = ReleaseStatus.Released;
        ReleaseFailureReason = null;

        if (contradicts)
        {
            attempt.ContradictedAt = at;
            return ProviderResult.NeedsReconciliation;
        }

        return alreadyReleased ? ProviderResult.Duplicate : ProviderResult.Applied;
    }

    /// <summary>A definite refusal. Only the current attempt can change the release status.</summary>
    public ProviderResult MarkReleaseFailed(Guid reference, string reason, DateTimeOffset at)
    {
        EnsureReleaseExists(nameof(MarkReleaseFailed));
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        var attempt = FindRelease(reference);
        if (attempt is null)
        {
            return ProviderResult.Ignored;
        }

        if (attempt.RefusedAt is not null)
        {
            return ProviderResult.Duplicate;
        }

        attempt.RefusedAt = at;

        if (attempt.Status == AttemptStatus.Succeeded)
        {
            attempt.ContradictedAt = at;
            return ProviderResult.NeedsReconciliation;
        }

        attempt.Status = AttemptStatus.Rejected;
        attempt.ResolvedAt = at;

        if (ReleaseStatus != ReleaseStatus.Pending || reference != ReleaseReference)
        {
            return ProviderResult.Ignored;
        }

        ReleaseStatus = ReleaseStatus.Failed;
        ReleaseFailureReason = reason;
        return ProviderResult.Applied;
    }

    /// <summary>Notes a timeout. The outcome is unknown, so no status changes.</summary>
    public ProviderResult RecordReleaseTimeout(Guid reference, DateTimeOffset at)
    {
        EnsureReleaseExists(nameof(RecordReleaseTimeout));

        var attempt = FindRelease(reference);
        if (attempt is not { Status: AttemptStatus.Pending })
        {
            return ProviderResult.Ignored;
        }

        attempt.LastTimedOutAt = at;
        return ProviderResult.Applied;
    }

    /// <summary>
    /// Starts a new attempt after a definite refusal. While one is already
    /// pending it adds nothing and returns that attempt's reference.
    /// </summary>
    public Guid StartNewReleaseAttempt(DateTimeOffset at)
    {
        switch (ReleaseStatus)
        {
            case ReleaseStatus.Failed:
                StartRelease(at);
                break;
            case ReleaseStatus.Pending:
                break;
            default:
                throw new InvalidReleaseTransitionException(ReleaseStatus, nameof(StartNewReleaseAttempt));
        }

        return _releaseAttempts[^1].Reference;
    }

    private void StartRelease(DateTimeOffset at)
    {
        _releaseAttempts.Add(new ReleaseAttempt(Guid.CreateVersion7(), at));
        ReleaseStatus = ReleaseStatus.Pending;
        ReleaseFailureReason = null;
    }

    private ReleaseAttempt? FindRelease(Guid reference) =>
        _releaseAttempts.FirstOrDefault(a => a.Reference == reference);

    private void EnsureReleaseExists(string action)
    {
        if (ReleaseStatus == ReleaseStatus.None)
        {
            throw new InvalidReleaseTransitionException(ReleaseStatus, action);
        }
    }
}
