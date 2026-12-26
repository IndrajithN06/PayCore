namespace PayCore.Domain.Payments;

/// <summary>Thrown when an action is not allowed in the payment's current status.</summary>
public class InvalidPaymentTransitionException : InvalidOperationException
{
    public InvalidPaymentTransitionException(PaymentStatus currentStatus, string action)
        : base($"Cannot {action} a payment in status {currentStatus}.")
    {
        CurrentStatus = currentStatus;
        Action = action;
    }

    public PaymentStatus CurrentStatus { get; }

    public string Action { get; }
}
