using PayCore.Domain.Payments;

namespace PayCore.Infrastructure.Payments;

/// <summary>
/// Where payments are kept. Every method takes the merchant, so there is no way
/// to ask for payments without saying whose.
/// </summary>
public interface IPaymentStore
{
    Task AddAsync(Guid merchantId, Payment payment, CancellationToken cancellationToken);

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
