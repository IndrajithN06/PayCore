using PayCore.Api.Payments;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class SampleDataTests(PostgresFixture db)
{
    [Fact]
    public async Task Seeded_captures_are_in_the_ledger_and_running_twice_adds_nothing()
    {
        using var api = new ApiFactory(db);
        var user = Guid.NewGuid();

        await SampleDataCommand.RunAsync(api.Services, user);
        await SampleDataCommand.RunAsync(api.Services, user);

        var captured = api.Rows(
            "SELECT id || ':' || amount_captured FROM paycore.payments WHERE amount_captured > 0 ORDER BY id");
        var posted = api.Rows(
            "SELECT payment_id || ':' || amount FROM paycore.ledger_transactions ORDER BY payment_id");
        Assert.NotEmpty(captured);
        Assert.Equal(captured, posted);
    }
}
