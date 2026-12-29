namespace PayCore.Domain.Payments;

/// <summary>Where the hold on uncaptured money stands. Separate from <see cref="PaymentStatus"/>.</summary>
public enum ReleaseStatus
{
    None,
    Pending,
    Released,
    Failed
}
