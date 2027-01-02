using PayCore.Domain.Ledger;
using PayCore.Domain.Payments;

namespace PayCore.Infrastructure.Payments;

/// <summary>
/// Where payments are kept. Every method takes the merchant, so there is no way
/// to ask for payments without saying whose.
/// </summary>
public interface IPaymentStore
{
    Task AddAsync(Guid merchantId, Payment payment, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the payment and the answer given for its key, both or neither.
    /// False, with nothing saved, if that key has already been used.
    /// </summary>
    Task<bool> TryAddAsync(
        Guid merchantId, Payment payment, IdempotencyRecord record, CancellationToken cancellationToken);

    /// <summary>What this merchant was already told for a key, or null.</summary>
    Task<IdempotencyRecord?> FindKeyAsync(
        Guid merchantId, string operation, string key, CancellationToken cancellationToken);

    /// <summary>Adds a posting to be written by the next <see cref="SaveAsync"/>.</summary>
    void AddPosting(LedgerTransaction posting);

    /// <summary>This merchant's postings for one payment, oldest first.</summary>
    Task<IReadOnlyList<LedgerTransaction>> ListPostingsAsync(
        Guid merchantId, Guid paymentId, CancellationToken cancellationToken);

    /// <summary>The whole payment with its history, or null if this merchant has no such payment.</summary>
    Task<Payment?> FindAsync(Guid merchantId, Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Newest first, then by id. The returned payments carry only what a list
    /// shows and must not be saved.
    /// </summary>
    Task<PaymentPage> ListAsync(
        Guid merchantId, PaymentStatus? status, int page, int pageSize, CancellationToken cancellationToken);

    Task<PaymentTotals> SummarizeAsync(Guid merchantId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves changes made to payments from <see cref="FindAsync"/>. It fails if
    /// someone else saved the same payment in the meantime.
    /// </summary>
    Task SaveAsync(CancellationToken cancellationToken);
}

public record PaymentPage(IReadOnlyList<Payment> Items, int Total);

public record PaymentTotals(
    IReadOnlyDictionary<PaymentStatus, int> CountsByStatus,
    int NeedingReconciliation,
    IReadOnlyDictionary<string, long> CapturedByCurrency);
