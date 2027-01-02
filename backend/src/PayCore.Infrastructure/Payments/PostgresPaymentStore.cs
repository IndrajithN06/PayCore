using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PayCore.Domain.Ledger;
using PayCore.Domain.Payments;
using PayCore.Infrastructure.Persistence;

namespace PayCore.Infrastructure.Payments;

public class PostgresPaymentStore(PayCoreDbContext db) : IPaymentStore
{
    public async Task AddAsync(Guid merchantId, Payment payment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);

        db.Payments.Add(payment);
        db.Entry(payment).Property(PayCoreDbContext.MerchantId).CurrentValue = merchantId;

        // One transaction covers the payment and all its attempts.
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TryAddAsync(
        Guid merchantId, Payment payment, IdempotencyRecord record, CancellationToken cancellationToken)
    {
        db.IdempotencyKeys.Add(record);

        try
        {
            // One SaveChanges is one transaction: the payment and the key commit together.
            await AddAsync(merchantId, payment, cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: PayCoreDbContext.IdempotencyPrimaryKey
        })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public Task<IdempotencyRecord?> FindKeyAsync(
        Guid merchantId, string operation, string key, CancellationToken cancellationToken) =>
        db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(
            r => r.MerchantId == merchantId && r.Operation == operation && r.Key == key, cancellationToken);

    public void AddPosting(LedgerTransaction posting) => db.LedgerTransactions.Add(posting);

    public async Task<IReadOnlyList<LedgerTransaction>> ListPostingsAsync(
        Guid merchantId, Guid paymentId, CancellationToken cancellationToken) =>
        await db.LedgerTransactions.AsNoTracking()
            .Where(t => t.MerchantId == merchantId && t.PaymentId == paymentId)
            .OrderBy(t => t.CreatedAt).ThenBy(t => t.Id)
            .ToListAsync(cancellationToken);

    public Task<Payment?> FindAsync(Guid merchantId, Guid id, CancellationToken cancellationToken) =>
        OwnedBy(merchantId)
            .Include(p => p.CaptureAttempts.OrderBy(a => EF.Property<int>(a, PayCoreDbContext.Sequence)))
            .Include(p => p.ReleaseAttempts.OrderBy(a => EF.Property<int>(a, PayCoreDbContext.Sequence)))
            .Include(p => p.CaptureLookups.OrderBy(a => EF.Property<int>(a, PayCoreDbContext.Sequence)))
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<PaymentPage> ListAsync(
        Guid merchantId, PaymentStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var matching = OwnedBy(merchantId).AsNoTracking();
        if (status is not null)
        {
            matching = matching.Where(p => p.Status == status);
        }

        var total = await matching.CountAsync(cancellationToken);

        // long, because a very large page number would overflow an int.
        var skip = (long)(page - 1) * pageSize;
        if (skip >= total)
        {
            return new PaymentPage([], total);
        }

        var items = await matching
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip((int)skip)
            .Take(pageSize)
            // The pending capture amount shown in a list is calculated from these.
            .Include(p => p.CaptureAttempts.OrderBy(a => EF.Property<int>(a, PayCoreDbContext.Sequence)))
            .ToListAsync(cancellationToken);

        return new PaymentPage(items, total);
    }

    public async Task<PaymentTotals> SummarizeAsync(Guid merchantId, CancellationToken cancellationToken)
    {
        // Repeatable read, so the three figures describe the same moment.
        await using var transaction =
            await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var payments = OwnedBy(merchantId);

        var counts = await payments
            .GroupBy(p => p.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

        var captured = await payments
            .GroupBy(p => p.Currency)
            .Select(g => new { g.Key, Total = g.Sum(p => p.AmountCaptured) })
            .ToDictionaryAsync(g => g.Key, g => g.Total, cancellationToken);

        var needing = await payments.CountAsync(p => p.CaptureNeedsReconciliation, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return new PaymentTotals(counts, needing, captured);
    }

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    private IQueryable<Payment> OwnedBy(Guid merchantId) =>
        db.Payments.Where(p => EF.Property<Guid>(p, PayCoreDbContext.MerchantId) == merchantId);
}
