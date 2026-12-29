namespace PayCore.Domain.Payments;

/// <summary>
/// A single attempt to take money for an order. All amounts are in the smallest
/// unit of <see cref="Currency"/> (paise, cents).
/// Status can only change through the action methods below.
/// </summary>
public partial class Payment
{
    private Payment(Guid orderId, long amount, string currency, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7();
        OrderId = orderId;
        Amount = amount;
        Currency = currency;
        CreatedAt = createdAt;
        Status = PaymentStatus.Created;
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public long Amount { get; private set; }

    public string Currency { get; private set; }

    public PaymentStatus Status { get; private set; }

    /// <summary>Zero until the bank authorizes.</summary>
    public long AmountAuthorized { get; private set; }

    public long AmountCaptured { get; private set; }

    public long AmountRefunded { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public long AmountReleased =>
        ReleaseStatus == ReleaseStatus.Released ? AmountAuthorized - AmountCaptured : 0;

    /// <summary>
    /// Still held by the bank, as far as confirmed messages tell us. Captured,
    /// released and outstanding always add up to <see cref="AmountAuthorized"/>.
    /// </summary>
    public long OutstandingAuthorization => AmountAuthorized - AmountCaptured - AmountReleased;

    public long RefundableAmount => AmountCaptured - AmountRefunded;

    public static Payment Create(Guid orderId, long amount, string currency, DateTimeOffset createdAt)
    {
        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("Order id is required.", nameof(orderId));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentNullException.ThrowIfNull(currency);

        if (currency.Length != 3 || !currency.All(char.IsAsciiLetterUpper))
        {
            throw new ArgumentException("Currency must be a 3-letter uppercase code.", nameof(currency));
        }

        return new Payment(orderId, amount, currency, createdAt);
    }

    /// <summary>The bank is holding the funds.</summary>
    public void Authorize()
    {
        EnsureStatus(nameof(Authorize), PaymentStatus.Created);

        AmountAuthorized = Amount;
        Status = PaymentStatus.Authorized;
    }

    /// <summary>
    /// Cancels the authorization. The hold counts as released only once the
    /// provider confirms it.
    /// </summary>
    public void Void(DateTimeOffset at)
    {
        EnsureStatus(nameof(Void), PaymentStatus.Authorized);
        EnsureNoOpenCapture(nameof(Void));

        Status = PaymentStatus.Voided;
        StartRelease(at);
    }

    /// <summary>
    /// Records a definite failure, such as a decline. Not for bank timeouts,
    /// where the outcome is unknown.
    /// </summary>
    public void Fail(string reason, DateTimeOffset at)
    {
        EnsureStatus(nameof(Fail), PaymentStatus.Created, PaymentStatus.Authorized);
        EnsureNoOpenCapture(nameof(Fail));
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        var holdsMoney = Status == PaymentStatus.Authorized;
        FailureReason = reason;
        Status = PaymentStatus.Failed;
        if (holdsMoney)
        {
            StartRelease(at);
        }
    }

    /// <summary>Returns captured money, in one refund or several.</summary>
    public void Refund(long amount)
    {
        EnsureStatus(nameof(Refund), PaymentStatus.Captured, PaymentStatus.PartiallyRefunded);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        // Compared with what is left, because AmountRefunded + amount could overflow.
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, RefundableAmount);

        AmountRefunded += amount;
        Status = AmountRefunded == AmountCaptured
            ? PaymentStatus.Refunded
            : PaymentStatus.PartiallyRefunded;
    }

    private void EnsureStatus(string action, params PaymentStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new InvalidPaymentTransitionException(Status, action);
        }
    }
}
