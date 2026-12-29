namespace PayCore.Domain.Payments;

/// <summary>What happened when a provider message was applied.</summary>
public enum ProviderResult
{
    Applied,
    Duplicate,
    Ignored,
    NeedsReconciliation
}
