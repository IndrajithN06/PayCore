namespace PayCore.Domain.Payments;

/// <summary>
/// What the provider said when the integration asked it directly. The domain
/// checks it for consistency, but cannot prove the call was really made.
/// </summary>
public record ProviderLookup(string LookupReference, long NetCapturedAmount, DateTimeOffset CheckedAt);
