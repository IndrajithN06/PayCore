namespace PayCore.Infrastructure.Banking;

/// <summary>
/// A SIMULATION, not a payment provider. It runs inside the API, answers at once,
/// holds no money and remembers nothing. The card token decides the answer.
/// <para>
/// Because nothing happens outside our database, a command can ask it and save the
/// result in one transaction. That is NOT possible with a real provider: its
/// operations and our transaction cannot commit together.
/// </para>
/// </summary>
public class MockBank
{
    public const string ApproveToken = "tok_approve";

    public const string DeclineToken = "tok_decline";

    public const string DeclineReason = "Declined by the mock bank.";

    public static bool IsKnownToken(string? token) => token is ApproveToken or DeclineToken;

    public bool Authorize(string token) => token switch
    {
        ApproveToken => true,
        DeclineToken => false,
        _ => throw new ArgumentException("Unknown test token.", nameof(token))
    };
}
