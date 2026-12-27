namespace PayCore.Domain.Payments;

/// <summary>Thrown when a release action is not allowed in the current release status.</summary>
public class InvalidReleaseTransitionException : InvalidOperationException
{
    public InvalidReleaseTransitionException(ReleaseStatus currentStatus, string action)
        : base($"Cannot {action} when the release status is {currentStatus}.")
    {
        CurrentStatus = currentStatus;
        Action = action;
    }

    public ReleaseStatus CurrentStatus { get; }

    public string Action { get; }
}
