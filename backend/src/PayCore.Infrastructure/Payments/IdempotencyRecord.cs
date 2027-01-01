namespace PayCore.Infrastructure.Payments;

/// <summary>
/// The answer already given for one merchant's key. It is written in the same
/// transaction as the work it describes, and never changed afterwards.
/// </summary>
public class IdempotencyRecord
{
    public const int MaxKeyLength = 128;

    public required Guid MerchantId { get; init; }

    /// <summary>What the key was used for, so one key cannot answer two kinds of request.</summary>
    public required string Operation { get; init; }

    public required string Key { get; init; }

    /// <summary>Fingerprint of the request, to notice a key reused for something else.</summary>
    public required string RequestHash { get; init; }

    public required Guid PaymentId { get; init; }

    public required int ResponseStatus { get; init; }

    /// <summary>The exact text that was sent, so a replay cannot differ from it.</summary>
    public required string ResponseBody { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
