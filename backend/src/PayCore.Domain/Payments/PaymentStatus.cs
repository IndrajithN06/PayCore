namespace PayCore.Domain.Payments;

public enum PaymentStatus
{
    Created,
    Authorized,
    Captured,
    PartiallyRefunded,
    Refunded,
    Voided,
    Failed
}
