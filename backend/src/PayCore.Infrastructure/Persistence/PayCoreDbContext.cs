using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PayCore.Domain.Ledger;
using PayCore.Domain.Merchants;
using PayCore.Domain.Payments;
using PayCore.Infrastructure.Payments;

namespace PayCore.Infrastructure.Persistence;

/// <summary>
/// Maps the domain to PostgreSQL. The domain knows nothing about this: EF Core
/// uses its private constructors and fields, so no rule had to be loosened.
/// Loading a row restores state without re-running domain methods, so the
/// database has its own check constraints.
/// </summary>
public class PayCoreDbContext(DbContextOptions<PayCoreDbContext> options) : DbContext(options)
{
    public const string Schema = "paycore";

    /// <summary>Named, so that a clash on it can be told apart from other errors.</summary>
    public const string IdempotencyPrimaryKey = "pk_idempotency_keys";

    /// <summary>Allows one posting of each kind for a payment.</summary>
    public const string LedgerOncePerPayment = "ux_ledger_transactions_payment_kind";

    /// <summary>Column only: the domain payment does not know its merchant.</summary>
    public const string MerchantId = "MerchantId";

    private const string PaymentId = "PaymentId";

    /// <summary>Keeps attempts in the order they were added, which the domain relies on.</summary>
    public const string Sequence = "Sequence";

    public DbSet<Merchant> Merchants => Set<Merchant>();

    public DbSet<MerchantUser> MerchantUsers => Set<MerchantUser>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<IdempotencyRecord> IdempotencyKeys => Set<IdempotencyRecord>();

    public DbSet<LedgerTransaction> LedgerTransactions => Set<LedgerTransaction>();

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareAggregates();
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Use SaveChangesAsync, which keeps payments consistent.");

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // PostgreSQL timestamptz accepts only UTC.
        builder.Properties<DateTimeOffset>().HaveConversion<UtcConverter>();
        builder.Properties<PaymentStatus>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<ReleaseStatus>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<AttemptStatus>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<MerchantRole>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<LedgerAccount>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<EntryDirection>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<LedgerKind>().HaveConversion<string>().HaveMaxLength(32);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema(Schema);

        model.Entity<Merchant>(merchant =>
        {
            merchant.ToTable("merchants");
            merchant.Property(m => m.Id).ValueGeneratedNever();
            merchant.Property(m => m.Name).HasMaxLength(Merchant.MaxNameLength);
            merchant.Property(m => m.CreatedAt);
            merchant.Property(m => m.UpdatedAt);
        });

        model.Entity<MerchantUser>(user =>
        {
            user.ToTable("merchant_users", t => t.HasCheckConstraint(
                "ck_merchant_users_role", "role in ('Owner', 'Admin', 'Viewer')"));
            user.Property(u => u.Id).ValueGeneratedNever();
            user.Property(u => u.MerchantId);
            user.Property(u => u.SupabaseUserId);
            user.Property(u => u.Role);
            user.Property(u => u.CreatedAt);
            // One merchant per user, for now. It also stops two onboarding requests both succeeding.
            user.HasIndex(u => u.SupabaseUserId).IsUnique();
            user.HasOne<Merchant>().WithMany().HasForeignKey(u => u.MerchantId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Payment>(payment =>
        {
            payment.ToTable("payments", t =>
            {
                t.HasCheckConstraint("ck_payments_amount", "amount > 0");
                t.HasCheckConstraint("ck_payments_authorized", "amount_authorized between 0 and amount");
                t.HasCheckConstraint("ck_payments_captured", "amount_captured between 0 and amount_authorized");
                t.HasCheckConstraint("ck_payments_refunded", "amount_refunded between 0 and amount_captured");
            });
            payment.Property(p => p.Id).ValueGeneratedNever();
            payment.Property<Guid>(MerchantId);
            payment.Property(p => p.OrderId);
            payment.Property(p => p.Amount);
            payment.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
            payment.Property(p => p.Status);
            payment.Property(p => p.ReleaseStatus);
            payment.Property(p => p.AmountAuthorized);
            payment.Property(p => p.AmountCaptured);
            payment.Property(p => p.AmountRefunded);
            payment.Property(p => p.FailureReason).HasMaxLength(500);
            payment.Property(p => p.ReleaseFailureReason).HasMaxLength(500);
            payment.Property(p => p.CaptureNeedsReconciliation);
            payment.Property(p => p.LastCaptureEventAt);
            payment.Property(p => p.CreatedAt);
            // Optimistic concurrency, using PostgreSQL's xmin column.
            payment.Property<uint>("Version").IsRowVersion();

            payment.HasOne<Merchant>().WithMany().HasForeignKey(MerchantId).OnDelete(DeleteBehavior.Restrict);
            // These match the list's filter and its newest-first order.
            payment.HasIndex(MerchantId, "CreatedAt", "Id").IsDescending(false, true, true);
            payment.HasIndex(MerchantId, "Status", "CreatedAt", "Id").IsDescending(false, false, true, true);

            payment.HasMany(p => p.CaptureAttempts).WithOne().HasForeignKey(PaymentId)
                .IsRequired().OnDelete(DeleteBehavior.Restrict);
            payment.HasMany(p => p.ReleaseAttempts).WithOne().HasForeignKey(PaymentId)
                .IsRequired().OnDelete(DeleteBehavior.Restrict);
            payment.HasMany(p => p.CaptureLookups).WithOne().HasForeignKey(PaymentId)
                .IsRequired().OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<CaptureAttempt>(attempt =>
        {
            attempt.ToTable("capture_attempts");
            attempt.Property<Guid>(PaymentId);
            attempt.Property<int>(Sequence);
            attempt.Property(a => a.Reference).ValueGeneratedNever();
            attempt.Property(a => a.Amount);
            attempt.Property(a => a.IssuedByUs);
            attempt.Property(a => a.StartedAt);
            attempt.Property(a => a.Status);
            attempt.Property(a => a.ResolvedAt);
            attempt.Property(a => a.ContradictedAt);
            attempt.Property(a => a.RefusedAt);
            attempt.Property(a => a.CapturedAmount);
            attempt.Property(a => a.ConflictingAmount);
            attempt.Property(a => a.ReversedAt);
            attempt.Property(a => a.ReversalReference).HasMaxLength(200);
            attempt.Property(a => a.ConflictingReversalReference).HasMaxLength(200);
            attempt.HasKey(PaymentId, "Reference");
        });

        model.Entity<ReleaseAttempt>(attempt =>
        {
            attempt.ToTable("release_attempts");
            attempt.Property<Guid>(PaymentId);
            attempt.Property<int>(Sequence);
            attempt.Property(a => a.Reference).ValueGeneratedNever();
            attempt.Property(a => a.StartedAt);
            attempt.Property(a => a.Status);
            attempt.Property(a => a.LastTimedOutAt);
            attempt.Property(a => a.ResolvedAt);
            attempt.Property(a => a.ContradictedAt);
            attempt.Property(a => a.RefusedAt);
            attempt.HasKey(PaymentId, "Reference");
        });

        model.Entity<ProviderLookup>(lookup =>
        {
            lookup.ToTable("capture_lookups");
            lookup.Property<long>("Id").ValueGeneratedOnAdd();
            lookup.HasKey("Id");
            lookup.Property<Guid>(PaymentId);
            lookup.Property<int>(Sequence);
            lookup.Property(l => l.LookupReference).HasMaxLength(200);
            lookup.Property(l => l.NetCapturedAmount);
            lookup.Property(l => l.CheckedAt);
        });

        model.Entity<IdempotencyRecord>(record =>
        {
            record.ToTable("idempotency_keys");
            // The database, not the application, decides which request used a key first.
            record.HasKey(r => new { r.MerchantId, r.Operation, r.Key }).HasName(IdempotencyPrimaryKey);
            record.Property(r => r.Operation).HasMaxLength(64);
            record.Property(r => r.Key).HasMaxLength(IdempotencyRecord.MaxKeyLength);
            record.Property(r => r.RequestHash).HasMaxLength(64).IsFixedLength();
            record.Property(r => r.PaymentId);
            record.Property(r => r.ResponseStatus);
            record.Property(r => r.ResponseBody);
            record.Property(r => r.CreatedAt);
            record.HasOne<Merchant>().WithMany().HasForeignKey(r => r.MerchantId).OnDelete(DeleteBehavior.Restrict);
            record.HasOne<Payment>().WithMany().HasForeignKey(r => r.PaymentId).OnDelete(DeleteBehavior.Restrict);
        });

        // Balance is checked by a database trigger, added in the migration.
        model.Entity<LedgerTransaction>(ledger =>
        {
            ledger.ToTable("ledger_transactions", t =>
                t.HasCheckConstraint("ck_ledger_transactions_amount", "amount > 0"));
            ledger.Property(t => t.Id).ValueGeneratedNever();
            ledger.Property(t => t.MerchantId);
            ledger.Property(t => t.PaymentId);
            ledger.Property(t => t.AttemptReference);
            ledger.Property(t => t.Kind);
            ledger.Property(t => t.Amount);
            ledger.Property(t => t.Currency).HasMaxLength(3).IsFixedLength();
            ledger.Property(t => t.CreatedAt);
            ledger.HasIndex(t => new { t.PaymentId, t.Kind }).IsUnique().HasDatabaseName(LedgerOncePerPayment);
            ledger.HasOne<Merchant>().WithMany().HasForeignKey(t => t.MerchantId).OnDelete(DeleteBehavior.Restrict);
            // A posting must belong to a capture attempt of that same payment.
            ledger.HasOne<CaptureAttempt>().WithMany()
                .HasForeignKey(t => new { t.PaymentId, t.AttemptReference }).OnDelete(DeleteBehavior.Restrict);

            ledger.OwnsMany(t => t.Entries, entry =>
            {
                entry.ToTable("ledger_entries", t =>
                    t.HasCheckConstraint("ck_ledger_entries_amount", "amount > 0"));
                entry.WithOwner().HasForeignKey("TransactionId");
                entry.Property<int>("LineNumber").ValueGeneratedOnAdd();
                entry.HasKey("TransactionId", "LineNumber");
                entry.Property(e => e.Account);
                entry.Property(e => e.Direction);
                entry.Property(e => e.Amount);
            });
        });

        UseSnakeCaseColumns(model);
    }

    /// <summary>
    /// Numbers child rows by their position, and makes a change to any child
    /// count as a change to the payment, so the version check covers all of it.
    /// </summary>
    private void PrepareAggregates()
    {
        ChangeTracker.DetectChanges();

        foreach (var entry in ChangeTracker.Entries<Payment>().ToList())
        {
            var payment = entry.Entity;
            var childChanged = Number(payment.CaptureAttempts)
                | Number(payment.ReleaseAttempts)
                | Number(payment.CaptureLookups);

            if (childChanged && entry.State == EntityState.Unchanged)
            {
                entry.Property(p => p.Status).IsModified = true;
            }
        }
    }

    private bool Number(IEnumerable<object> children)
    {
        var changed = false;
        var position = 0;
        foreach (var child in children)
        {
            EntityEntry entry = Entry(child);
            if (entry.State == EntityState.Added)
            {
                entry.Property(Sequence).CurrentValue = position;
            }
            changed |= entry.State is EntityState.Added or EntityState.Modified;
            position++;
        }

        return changed;
    }

    private static void UseSnakeCaseColumns(ModelBuilder model)
    {
        foreach (var property in model.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
        {
            // The row version is PostgreSQL's own xmin column, so its name is left alone.
            if (property.Name != "Version")
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }
        }
    }

    private static string ToSnakeCase(string name)
    {
        var text = new StringBuilder();
        foreach (var letter in name)
        {
            if (char.IsUpper(letter) && text.Length > 0)
            {
                text.Append('_');
            }
            text.Append(char.ToLowerInvariant(letter));
        }

        return text.ToString();
    }

    private sealed class UtcConverter() : ValueConverter<DateTimeOffset, DateTimeOffset>(
        value => value.ToUniversalTime(),
        value => value.ToUniversalTime());
}
