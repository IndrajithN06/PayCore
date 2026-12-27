namespace PayCore.Domain.Payments;

/// <summary>One instruction to release the uncaptured hold.</summary>
public class ReleaseAttempt
{
    internal ReleaseAttempt(Guid reference, DateTimeOffset startedAt)
    {
        Reference = reference;
        StartedAt = startedAt;
    }

    /// <summary>Our id for this attempt, sent to the provider as its idempotency key.</summary>
    public Guid Reference { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public AttemptStatus Status { get; internal set; }

    public DateTimeOffset? LastTimedOutAt { get; internal set; }

    public DateTimeOffset? ResolvedAt { get; internal set; }

    public DateTimeOffset? ContradictedAt { get; internal set; }

    /// <summary>When a refusal was first reported, so that a redelivery is recognised.</summary>
    public DateTimeOffset? RefusedAt { get; internal set; }
}
