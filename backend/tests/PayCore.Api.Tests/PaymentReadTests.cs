using System.Net;
using PayCore.Api.Payments;
using PayCore.Domain.Ledger;
using PayCore.Domain.Payments;
using PayCore.Infrastructure.Payments;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class PaymentReadTests(PostgresFixture db)
{
    private static readonly string[] SummaryFields =
    [
        "amount", "captureNeedsReconciliation", "createdAt", "currency", "id", "orderId",
        "pendingCaptureAmount", "releaseStatus", "status"
    ];

    private static void Authorize(Payment payment) => payment.Authorize();

    private static void CapturePart(Payment payment)
    {
        payment.Authorize();
        var reference = payment.StartCapture(1_200_00, ApiFactory.Noon.AddMinutes(1));
        payment.ConfirmCapture(reference, 1_200_00, ApiFactory.Noon.AddMinutes(2));
    }

    [Fact]
    public async Task Empty_list()
    {
        using var api = new ApiFactory(db);

        var list = await api.CreateClient().GetJson("/api/payments");

        Assert.Empty(list.Ids());
        Assert.Equal(1, list.GetProperty("page").GetInt32());
        Assert.Equal(20, list.GetProperty("pageSize").GetInt32());
        Assert.Equal(0, list.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Pages_are_newest_first()
    {
        using var api = new ApiFactory(db);
        var oldest = api.Add(minute: 1);
        var newest = api.Add(minute: 3);
        var middle = api.Add(minute: 2);
        var client = api.CreateClient();

        var first = await client.GetJson("/api/payments?page=1&pageSize=2");
        var second = await client.GetJson("/api/payments?page=2&pageSize=2");

        Assert.Equal([newest.Id, middle.Id], first.Ids());
        Assert.Equal([oldest.Id], second.Ids());
        Assert.Equal(3, second.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Equal_timestamps_keep_one_order_across_requests_and_pages()
    {
        using var api = new ApiFactory(db);
        var expected = Enumerable.Range(0, 5).Select(_ => api.Add(minute: 0).Id).OrderDescending().ToArray();
        var client = api.CreateClient();

        var once = await client.GetJson("/api/payments");
        var again = await client.GetJson("/api/payments");
        var paged = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            paged.AddRange((await client.GetJson($"/api/payments?page={page}&pageSize=2")).Ids());
        }

        Assert.Equal(expected, once.Ids());
        Assert.Equal(expected, again.Ids());
        Assert.Equal(expected, paged);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public async Task Page_past_the_end_is_empty_with_the_correct_total(int page)
    {
        using var api = new ApiFactory(db);
        api.Add();

        var list = await api.CreateClient().GetJson($"/api/payments?page={page}&pageSize=100");

        Assert.Empty(list.Ids());
        Assert.Equal(page, list.GetProperty("page").GetInt32());
        Assert.Equal(1, list.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Status_filter_returns_only_that_status_and_counts_it()
    {
        using var api = new ApiFactory(db);
        api.Add();
        var authorized = api.Add(arrange: Authorize);

        var list = await api.CreateClient().GetJson("/api/payments?status=Authorized");

        Assert.Equal([authorized.Id], list.Ids());
        Assert.Equal(1, list.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("status=captured", "status")]
    [InlineData("status=Unknown", "status")]
    [InlineData("status=2", "status")]
    [InlineData("status=", "status")]
    [InlineData("status=Captured,Failed", "status")]
    [InlineData("page=0", "page")]
    [InlineData("page=-1", "page")]
    [InlineData("page=abc", "page")]
    [InlineData("page=2147483648", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=101", "pageSize")]
    [InlineData("pageSize=1.5", "pageSize")]
    public async Task Invalid_query_returns_400_naming_the_field(string queryString, string field)
    {
        using var api = new ApiFactory(db);

        var problem = await api.CreateClient()
            .GetJson($"/api/payments?{queryString}", HttpStatusCode.BadRequest);

        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal([field], problem.GetProperty("errors").Names());
    }

    [Fact]
    public async Task Enums_are_text_and_the_summary_has_exactly_the_agreed_fields()
    {
        using var api = new ApiFactory(db);
        api.Add(arrange: CapturePart);

        var item = (await api.CreateClient().GetJson("/api/payments")).GetProperty("items")[0];

        Assert.Equal(SummaryFields, item.Names());
        Assert.Equal("Captured", item.GetProperty("status").GetString());
        Assert.Equal("Pending", item.GetProperty("releaseStatus").GetString());
    }

    [Fact]
    public async Task Details_map_a_partial_capture_before_and_after_release()
    {
        using var api = new ApiFactory(db);
        var payment = api.Add(arrange: CapturePart);
        var client = api.CreateClient();

        var before = await client.GetJson($"/api/payments/{payment.Id}");
        api.Update(payment.Id, p => p.ConfirmRelease(p.ReleaseReference!.Value, 800_00, ApiFactory.Noon.AddMinutes(3)));
        var after = await client.GetJson($"/api/payments/{payment.Id}");

        Assert.Equal(payment.OrderId, before.GetProperty("orderId").GetGuid());
        Assert.Equal(2_000_00, before.GetProperty("amount").GetInt64());
        Assert.Equal(2_000_00, before.GetProperty("amountAuthorized").GetInt64());
        Assert.Equal(1_200_00, before.GetProperty("amountCaptured").GetInt64());
        Assert.Equal(0, before.GetProperty("amountReleased").GetInt64());
        Assert.Equal(800_00, before.GetProperty("outstandingAuthorization").GetInt64());

        var capture = before.GetProperty("captureAttempts")[0];
        Assert.Equal(1_200_00, capture.GetProperty("amount").GetInt64());
        Assert.Equal("Succeeded", capture.GetProperty("status").GetString());
        Assert.Equal(ApiFactory.Noon.AddMinutes(1), capture.GetProperty("startedAt").GetDateTimeOffset());
        Assert.Equal(ApiFactory.Noon.AddMinutes(2), capture.GetProperty("resolvedAt").GetDateTimeOffset());
        Assert.Equal("Pending", before.GetProperty("releaseAttempts")[0].GetProperty("status").GetString());

        Assert.Equal(800_00, after.GetProperty("amountReleased").GetInt64());
        Assert.Equal(0, after.GetProperty("outstandingAuthorization").GetInt64());
        Assert.Equal("Released", after.GetProperty("releaseStatus").GetString());
        Assert.Equal("Succeeded", after.GetProperty("releaseAttempts")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Details_expose_no_provider_references_or_refund_figures()
    {
        using var api = new ApiFactory(db);
        var payment = api.Add(arrange: CapturePart);
        var client = api.CreateClient();

        var body = await client.GetStringAsync($"/api/payments/{payment.Id}");
        var detail = await client.GetJson($"/api/payments/{payment.Id}");

        Assert.DoesNotContain(payment.CaptureReference.ToString()!, body);
        Assert.DoesNotContain(payment.ReleaseReference.ToString()!, body);
        Assert.Equal(
            SummaryFields.Concat(
            [
                "amountAuthorized", "amountCaptured", "amountReleased", "outstandingAuthorization",
                "failureReason", "releaseFailureReason", "captureAttempts", "releaseAttempts"
            ]).Order(),
            detail.Names());
        Assert.Equal(["amount", "resolvedAt", "startedAt", "status"], detail.GetProperty("captureAttempts")[0].Names());
        Assert.Equal(["resolvedAt", "startedAt", "status"], detail.GetProperty("releaseAttempts")[0].Names());
    }

    [Theory]
    [InlineData("019f0000-0000-7000-8000-000000000001")]
    [InlineData("not-an-id")]
    public async Task Unknown_payment_returns_404_as_problem_details(string id)
    {
        using var api = new ApiFactory(db);

        var problem = await api.CreateClient().GetJson($"/api/payments/{id}", HttpStatusCode.NotFound);

        Assert.Equal(404, problem.GetProperty("status").GetInt32());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task Starting_the_API_never_adds_sample_data(string environment)
    {
        using var api = new ApiFactory(db, environment);

        var list = await api.CreateClient().GetJson("/api/payments");

        Assert.Equal(0, list.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Sample_command_covers_every_status_once_and_only_for_its_own_merchant()
    {
        using var api = new ApiFactory(db, "Development");
        var developer = Guid.NewGuid();
        var someoneElse = api.CreateClient();

        var first = await SampleDataCommand.RunAsync(api.Services, developer);
        var second = await SampleDataCommand.RunAsync(api.Services, developer);

        var items = (await api.ClientFor(developer).GetJson("/api/payments?pageSize=100"))
            .GetProperty("items").EnumerateArray().ToList();
        Assert.StartsWith("Added 12", first);
        Assert.Contains("Nothing was added", second);
        Assert.Equal(12, items.Count);
        Assert.Equal(
            Enum.GetNames<PaymentStatus>().Order(),
            items.Select(i => i.GetProperty("status").GetString()!).Distinct().Order());
        Assert.Equal(
            Enum.GetNames<ReleaseStatus>().Order(),
            items.Select(i => i.GetProperty("releaseStatus").GetString()!).Distinct().Order());
        Assert.Contains(items, i => i.GetProperty("captureNeedsReconciliation").GetBoolean());
        Assert.Contains(items, i => i.GetProperty("pendingCaptureAmount").GetInt64() > 0);
        Assert.Empty((await someoneElse.GetJson("/api/payments")).Ids());
    }

    [Fact]
    public async Task Sample_command_will_not_touch_a_real_merchant()
    {
        using var api = new ApiFactory(db, "Development");

        var result = await SampleDataCommand.RunAsync(api.Services, api.OwnerId);

        Assert.Contains("already belongs to 'Test Merchant'", result);
        Assert.Empty(api.All());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task Unexpected_error_returns_500_without_internal_details(string environment)
    {
        using var api = new ApiFactory(db, environment, new BrokenStore());
        var client = api.CreateClient();

        var response = await client.GetAsync("/api/payments");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(BrokenStore.Secret, body);
        Assert.DoesNotContain("InvalidOperationException", body);
        Assert.DoesNotContain(nameof(BrokenStore), body);
        Assert.DoesNotContain(" at ", body);
    }

    private sealed class BrokenStore : IPaymentStore
    {
        public const string Secret = "connection string leaked";

        private static Exception Broken() => new InvalidOperationException(Secret);

        public Task AddAsync(Guid merchantId, Payment payment, CancellationToken cancellationToken) => throw Broken();

        public Task<bool> TryAddAsync(
            Guid merchantId, Payment payment, IdempotencyRecord record, CancellationToken cancellationToken) =>
            throw Broken();

        public Task<IdempotencyRecord?> FindKeyAsync(
            Guid merchantId, string operation, string key, CancellationToken cancellationToken) => throw Broken();

        public void AddPosting(LedgerTransaction posting) => throw Broken();

        public Task<IReadOnlyList<LedgerTransaction>> ListPostingsAsync(
            Guid merchantId, Guid paymentId, CancellationToken cancellationToken) => throw Broken();

        public Task<Payment?> FindAsync(Guid merchantId, Guid id, CancellationToken cancellationToken) => throw Broken();

        public Task<PaymentPage> ListAsync(
            Guid merchantId, PaymentStatus? status, int page, int pageSize, CancellationToken cancellationToken) =>
            throw Broken();

        public Task<PaymentTotals> SummarizeAsync(Guid merchantId, CancellationToken cancellationToken) => throw Broken();

        public Task SaveAsync(CancellationToken cancellationToken) => throw Broken();
    }
}
