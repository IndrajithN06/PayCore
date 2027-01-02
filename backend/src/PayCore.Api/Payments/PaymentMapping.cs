using PayCore.Domain.Ledger;
using PayCore.Domain.Payments;

namespace PayCore.Api.Payments;

/// <summary>Copies the fields we choose to publish from a domain payment.</summary>
public static class PaymentMapping
{
    public static PaymentSummary ToSummary(this Payment payment) => new(
        payment.Id,
        payment.OrderId,
        payment.Amount,
        payment.Currency,
        payment.Status,
        payment.ReleaseStatus,
        payment.PendingCaptureAmount,
        payment.CaptureNeedsReconciliation,
        payment.CreatedAt);

    public static LedgerTransactionResponse ToResponse(this LedgerTransaction posting) => new(
        posting.Id,
        posting.Kind,
        posting.Amount,
        posting.Currency,
        posting.CreatedAt,
        posting.Entries
            .OrderBy(e => e.Direction)
            .Select(e => new LedgerEntryResponse(e.Account, e.Direction, e.Amount))
            .ToList());

    public static PaymentDetail ToDetail(this Payment payment) => new(
        payment.Id,
        payment.OrderId,
        payment.Amount,
        payment.Currency,
        payment.Status,
        payment.ReleaseStatus,
        payment.PendingCaptureAmount,
        payment.CaptureNeedsReconciliation,
        payment.CreatedAt,
        payment.AmountAuthorized,
        payment.AmountCaptured,
        payment.AmountReleased,
        payment.OutstandingAuthorization,
        payment.FailureReason,
        payment.ReleaseFailureReason,
        payment.CaptureAttempts
            .Select(a => new CaptureAttemptResponse(a.Amount, a.Status, a.StartedAt, a.ResolvedAt))
            .ToList(),
        payment.ReleaseAttempts
            .Select(a => new ReleaseAttemptResponse(a.Status, a.StartedAt, a.ResolvedAt))
            .ToList());
}
