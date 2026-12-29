namespace PayCore.Domain.Payments;

/// <summary>One capture instruction, or a success the provider reported for one we never issued.</summary>
public class CaptureAttempt
{
    internal CaptureAttempt(Guid reference, long amount, bool issuedByUs, DateTimeOffset? startedAt)
    {
        Reference = reference;
        Amount = amount;
        IssuedByUs = issuedByUs;
        StartedAt = startedAt;
    }

    public Guid Reference { get; private set; }

    /// <summary>What we asked for. For an attempt we did not issue, what the provider reported.</summary>
    public long Amount { get; private set; }

    public bool IssuedByUs { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public AttemptStatus Status { get; internal set; }

    public DateTimeOffset? ResolvedAt { get; internal set; }

    public DateTimeOffset? ContradictedAt { get; internal set; }

    /// <summary>When a refusal was first reported, so that a redelivery is recognised.</summary>
    public DateTimeOffset? RefusedAt { get; internal set; }

    /// <summary>What the provider says it took. Zero unless it reported success.</summary>
    public long CapturedAmount { get; internal set; }

    /// <summary>A later success report that disagreed with <see cref="CapturedAmount"/>.</summary>
    public long? ConflictingAmount { get; internal set; }

    public DateTimeOffset? ReversedAt { get; internal set; }

    public string? ReversalReference { get; internal set; }

    /// <summary>A second, different reversal reference reported for this attempt.</summary>
    public string? ConflictingReversalReference { get; internal set; }
}
