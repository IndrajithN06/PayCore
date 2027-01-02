using PayCore.Domain.Ledger;
using PayCore.Domain.Payments;
using PayCore.Infrastructure.Payments;

namespace PayCore.Api.Payments;

// The JSON the API promises. Changing a property here changes the contract.
// Money is a whole number in the smallest unit (paise for INR).

public record PaymentSummary(
    Guid Id,
    Guid OrderId,
    long Amount,
    string Currency,
    PaymentStatus Status,
    ReleaseStatus ReleaseStatus,
    long PendingCaptureAmount,
    bool CaptureNeedsReconciliation,
    DateTimeOffset CreatedAt);

public record PaymentList(IReadOnlyList<PaymentSummary> Items, int Page, int PageSize, int Total);

public record PaymentDetail(
    Guid Id,
    Guid OrderId,
    long Amount,
    string Currency,
    PaymentStatus Status,
    ReleaseStatus ReleaseStatus,
    long PendingCaptureAmount,
    bool CaptureNeedsReconciliation,
    DateTimeOffset CreatedAt,
    long AmountAuthorized,
    long AmountCaptured,
    long AmountReleased,
    long OutstandingAuthorization,
    string? FailureReason,
    string? ReleaseFailureReason,
    IReadOnlyList<CaptureAttemptResponse> CaptureAttempts,
    IReadOnlyList<ReleaseAttemptResponse> ReleaseAttempts);

public record CaptureAttemptResponse(
    long Amount,
    AttemptStatus Status,
    DateTimeOffset? StartedAt,
    DateTimeOffset? ResolvedAt);

public record ReleaseAttemptResponse(
    AttemptStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? ResolvedAt);

// Nullable, so that a missing field is reported as missing instead of becoming zero.
public record CreatePaymentRequest(Guid? OrderId, long? Amount, string? Currency);

/// <summary>A test token such as <c>tok_approve</c>. Never a card number.</summary>
public record AuthorizeRequest(string? CardToken);

// Nullable, so that a missing amount is reported as missing instead of becoming zero.
public record CaptureRequest(long? Amount);

public abstract record CaptureResult
{
    public sealed record Captured(PaymentDetail Payment) : CaptureResult;

    public sealed record MoreThanHeld(long Held) : CaptureResult;
}

public record LedgerTransactionResponse(
    Guid Id,
    LedgerKind Kind,
    long Amount,
    string Currency,
    DateTimeOffset CreatedAt,
    IReadOnlyList<LedgerEntryResponse> Entries);

public record LedgerEntryResponse(LedgerAccount Account, EntryDirection Direction, long Amount);

public abstract record CreateResult
{
    /// <summary>The stored response, new or replayed.</summary>
    public sealed record Answer(IdempotencyRecord Record, bool Replayed) : CreateResult;

    /// <summary>The key was used before for a different request.</summary>
    public sealed record KeyReused : CreateResult;
}

/// <summary>A list request that has already been checked.</summary>
public record PaymentListQuery(PaymentStatus? Status, int Page, int PageSize);
