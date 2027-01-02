using PayCore.Domain.Ledger;

namespace PayCore.Domain.Tests.Ledger;

public class LedgerTransactionTests
{
    private static LedgerTransaction Capture(long amount) => LedgerTransaction.ForCapture(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), amount, "INR", DateTimeOffset.UnixEpoch);

    [Fact]
    public void A_capture_debits_clearing_and_credits_the_merchant_equally()
    {
        var transaction = Capture(1_200_00);

        Assert.Equal(1_200_00, transaction.Amount);
        Assert.Equal(
            [
                (LedgerAccount.ProviderClearing, EntryDirection.Debit, 1_200_00),
                (LedgerAccount.MerchantPayable, EntryDirection.Credit, 1_200_00)
            ],
            transaction.Entries.Select(e => (e.Account, e.Direction, (int)e.Amount)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void An_amount_that_is_not_positive_is_refused(long amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Capture(amount));
}
