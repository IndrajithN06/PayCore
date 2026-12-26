namespace PayCore.Domain.Payments;

/// <summary>
/// A single attempt to take money for an order. All amounts are in the smallest
/// unit of <see cref="Currency"/> (paise, cents).
/// Status can only change through the action methods below.
/// </summary>
public class Payment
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

    public long AmountCaptured { get; private set; }

    public long AmountRefunded { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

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

        Status = PaymentStatus.Authorized;
    }

    /// <summary>
    /// Takes the held funds, in full or part. Allowed once: whatever is not
    /// captured now can never be captured.
    /// </summary>
    public void Capture(long amount)
    {
        EnsureStatus(nameof(Capture), PaymentStatus.Authorized);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, Amount);

        AmountCaptured = amount;
        Status = PaymentStatus.Captured;
    }

    /// <summary>Releases the hold without taking any money.</summary>
    public void Void()
    {
        EnsureStatus(nameof(Void), PaymentStatus.Authorized);

        Status = PaymentStatus.Voided;
    }

    /// <summary>
    /// Records a definite failure, such as a decline. Not for bank timeouts,
    /// where the outcome is unknown.
    /// </summary>
    public void Fail(string reason)
    {
        EnsureStatus(nameof(Fail), PaymentStatus.Created, PaymentStatus.Authorized);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        FailureReason = reason;
        Status = PaymentStatus.Failed;
    }

    /// <summary>Returns captured money, in one refund or several.</summary>
    public void Refund(long amount)
    {
        EnsureStatus(nameof(Refund), PaymentStatus.Captured, PaymentStatus.PartiallyRefunded);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        // Compared with what is left, because AmountRefunded + amount could overflow.
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, AmountCaptured - AmountRefunded);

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
