namespace PayCore.Domain.Payments;

/// <summary>Outcome of one instruction sent to the provider. A timeout is not an outcome.</summary>
public enum AttemptStatus
{
    Pending,
    Rejected,
    Succeeded
}
