namespace PayCore.Domain.Ledger;

public enum LedgerAccount
{
    /// <summary>Money the provider owes us.</summary>
    ProviderClearing,

    /// <summary>Money we owe the merchant.</summary>
    MerchantPayable
}

public enum EntryDirection
{
    Debit,
    Credit
}

public enum LedgerKind
{
    Capture
}

/// <summary>One line: an amount on one side of one account.</summary>
public class LedgerEntry
{
    private LedgerEntry()
    {
    }

    internal LedgerEntry(LedgerAccount account, EntryDirection direction, long amount)
    {
        Account = account;
        Direction = direction;
        Amount = amount;
    }

    public LedgerAccount Account { get; private set; }

    public EntryDirection Direction { get; private set; }

    /// <summary>Always positive; the direction says which side.</summary>
    public long Amount { get; private set; }
}

/// <summary>
/// One money movement, written as lines whose debits and credits are equal.
/// It is never changed afterwards.
/// </summary>
public class LedgerTransaction
{
    private readonly List<LedgerEntry> _entries = [];

    private LedgerTransaction()
    {
    }

    public Guid Id { get; private set; }

    public Guid MerchantId { get; private set; }

    public Guid PaymentId { get; private set; }

    /// <summary>The capture attempt this records.</summary>
    public Guid AttemptReference { get; private set; }

    public LedgerKind Kind { get; private set; }

    public long Amount { get; private set; }

    public string Currency { get; private set; } = "";

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<LedgerEntry> Entries => _entries.AsReadOnly();

    /// <summary>A capture: the provider owes us, and we owe the merchant.</summary>
    public static LedgerTransaction ForCapture(
        Guid merchantId, Guid paymentId, Guid attemptReference, long amount, string currency, DateTimeOffset at)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        var transaction = new LedgerTransaction
        {
            Id = Guid.CreateVersion7(),
            MerchantId = merchantId,
            PaymentId = paymentId,
            AttemptReference = attemptReference,
            Kind = LedgerKind.Capture,
            Amount = amount,
            Currency = currency,
            CreatedAt = at
        };
        transaction._entries.Add(new LedgerEntry(LedgerAccount.ProviderClearing, EntryDirection.Debit, amount));
        transaction._entries.Add(new LedgerEntry(LedgerAccount.MerchantPayable, EntryDirection.Credit, amount));

        return transaction;
    }
}
