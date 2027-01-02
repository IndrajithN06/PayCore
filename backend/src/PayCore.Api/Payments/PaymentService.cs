using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PayCore.Api.Auth;
using PayCore.Api.Dashboard;
using PayCore.Domain.Ledger;
using PayCore.Domain.Payments;
using PayCore.Infrastructure.Banking;
using PayCore.Infrastructure.Payments;

namespace PayCore.Api.Payments;

public class PaymentService(
    IPaymentStore store, CurrentMerchant merchant, MockBank bank, TimeProvider time)
{
    /// <summary>The largest whole number JavaScript holds exactly.</summary>
    public const long MaxAmount = 9_007_199_254_740_991;

    private const string SupportedCurrency = "INR";
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    /// <summary>
    /// Checks the raw query string values. Returns the errors by field name;
    /// when there are none, <paramref name="query"/> is ready to use.
    /// </summary>
    public static Dictionary<string, string[]> Validate(
        string? status, string? page, string? pageSize, out PaymentListQuery query)
    {
        var errors = new Dictionary<string, string[]>();

        PaymentStatus? wantedStatus = null;
        if (status is not null)
        {
            // Compared with the names, because Enum.Parse would also accept "captured" or "2".
            if (Enum.GetNames<PaymentStatus>().Contains(status, StringComparer.Ordinal))
            {
                wantedStatus = Enum.Parse<PaymentStatus>(status);
            }
            else
            {
                errors["status"] = [$"Status must be one of: {string.Join(", ", Enum.GetNames<PaymentStatus>())}."];
            }
        }

        var pageNumber = 1;
        if (page is not null && (!TryParseWholeNumber(page, out pageNumber) || pageNumber < 1))
        {
            errors["page"] = ["Page must be a whole number of at least 1."];
        }

        var size = DefaultPageSize;
        if (pageSize is not null && (!TryParseWholeNumber(pageSize, out size) || size < 1 || size > MaxPageSize))
        {
            errors["pageSize"] = [$"Page size must be a whole number from 1 to {MaxPageSize}."];
        }

        query = new PaymentListQuery(wantedStatus, pageNumber, size);
        return errors;
    }

    // Every method starts from the caller's own merchant. No id from the request can change it.

    public async Task<PaymentList> ListAsync(PaymentListQuery query, CancellationToken cancellationToken)
    {
        var page = await store.ListAsync(
            await merchant.RequireIdAsync(), query.Status, query.Page, query.PageSize, cancellationToken);

        return new PaymentList(
            page.Items.Select(p => p.ToSummary()).ToList(), query.Page, query.PageSize, page.Total);
    }

    public async Task<PaymentDetail?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        (await store.FindAsync(await merchant.RequireIdAsync(), id, cancellationToken))?.ToDetail();

    public static Dictionary<string, string[]> Validate(CreatePaymentRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.OrderId is null || request.OrderId == Guid.Empty)
        {
            errors["orderId"] = ["Order id is required."];
        }

        if (request.Amount is null or < 1 or > MaxAmount)
        {
            errors["amount"] = [$"Amount must be a whole number of paise from 1 to {MaxAmount}."];
        }

        if (request.Currency != SupportedCurrency)
        {
            errors["currency"] = [$"Currency must be {SupportedCurrency}."];
        }

        return errors;
    }

    public static bool IsValidKey(string? key) =>
        key is { Length: > 0 and <= IdempotencyRecord.MaxKeyLength } && key.All(c => c is > ' ' and <= '~');

    /// <summary>
    /// Records a new payment, once per key. No money moves. The request must
    /// already have passed <see cref="Validate(CreatePaymentRequest)"/>.
    /// </summary>
    public async Task<CreateResult> CreateAsync(
        CreatePaymentRequest request, string key, JsonSerializerOptions json, CancellationToken cancellationToken)
    {
        const string operation = "payments.create";
        var merchantId = await merchant.RequireIdAsync();
        var hash = Fingerprint(operation, request);

        var earlier = await store.FindKeyAsync(merchantId, operation, key, cancellationToken);
        if (earlier is not null)
        {
            return Replay(earlier, hash);
        }

        var createdAt = Now();

        var payment = Payment.Create(
            request.OrderId!.Value, request.Amount!.Value, request.Currency!, createdAt);
        var record = new IdempotencyRecord
        {
            MerchantId = merchantId,
            Operation = operation,
            Key = key,
            RequestHash = hash,
            PaymentId = payment.Id,
            ResponseStatus = StatusCodes.Status201Created,
            ResponseBody = JsonSerializer.Serialize(payment.ToSummary(), json),
            CreatedAt = createdAt
        };

        if (await store.TryAddAsync(merchantId, payment, record, cancellationToken))
        {
            return new CreateResult.Answer(record, Replayed: false);
        }

        // Another request committed this key while we were working. Ours saved nothing.
        var winner = await store.FindKeyAsync(merchantId, operation, key, cancellationToken)
            ?? throw new InvalidOperationException("The key is taken but cannot be read.");
        return Replay(winner, hash);
    }

    private static CreateResult Replay(IdempotencyRecord record, string hash) =>
        record.RequestHash == hash
            ? new CreateResult.Answer(record, Replayed: true)
            : new CreateResult.KeyReused();

    // Built from the checked values, so spacing, field order and letter case do not matter.
    private static string Fingerprint(string operation, CreatePaymentRequest request) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(
            CultureInfo.InvariantCulture,
            $"v1|{operation}|{request.OrderId:D}|{request.Amount}|{request.Currency}"))));

    // The commands below ask the mock bank and save in one transaction. That is only
    // sound because the bank is a simulation inside this process (see MockBank).

    /// <summary>Null if this merchant has no such payment.</summary>
    public Task<PaymentDetail?> AuthorizeAsync(Guid id, string cardToken, CancellationToken cancellationToken) =>
        ChangeAsync(id, payment =>
        {
            if (bank.Authorize(cardToken))
            {
                payment.Authorize();
            }
            else
            {
                payment.Fail(MockBank.DeclineReason, Now());
            }
        }, cancellationToken);

    /// <summary>Cancels the hold. The mock bank confirms the release at once.</summary>
    public Task<PaymentDetail?> VoidAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, payment =>
        {
            payment.Void(Now());
            payment.ConfirmRelease(payment.ReleaseReference!.Value, payment.OutstandingAuthorization, Now());
        }, cancellationToken);

    /// <summary>
    /// Takes all or part of the hold, releases the rest and posts the ledger, all in
    /// one save. The mock bank always accepts a capture the payment's rules allow.
    /// Returns null if this merchant has no such payment.
    /// </summary>
    public async Task<CaptureResult?> CaptureAsync(Guid id, long amount, CancellationToken cancellationToken)
    {
        var merchantId = await merchant.RequireIdAsync();
        var payment = await store.FindAsync(merchantId, id, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        // Only a hold can be exceeded; in any other state the domain refuses the capture itself.
        if (payment.Status == PaymentStatus.Authorized && amount > payment.AmountAuthorized)
        {
            return new CaptureResult.MoreThanHeld(payment.AmountAuthorized);
        }

        var at = Now();
        var reference = payment.StartCapture(amount, at);
        if (payment.ConfirmCapture(reference, amount, at) != ProviderResult.Applied)
        {
            throw new InvalidOperationException("A new capture attempt was not accepted.");
        }

        if (payment.ReleaseStatus == ReleaseStatus.Pending)
        {
            payment.ConfirmRelease(payment.ReleaseReference!.Value, payment.OutstandingAuthorization, at);
        }

        store.AddPosting(LedgerTransaction.ForCapture(
            merchantId, payment.Id, reference, amount, payment.Currency, at));
        await store.SaveAsync(cancellationToken);
        return new CaptureResult.Captured(payment.ToDetail());
    }

    /// <summary>Null if this merchant has no such payment.</summary>
    public async Task<IReadOnlyList<LedgerTransactionResponse>?> LedgerAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var merchantId = await merchant.RequireIdAsync();
        if (await store.FindAsync(merchantId, id, cancellationToken) is null)
        {
            return null;
        }

        var postings = await store.ListPostingsAsync(merchantId, id, cancellationToken);
        return postings.Select(p => p.ToResponse()).ToList();
    }

    private async Task<PaymentDetail?> ChangeAsync(
        Guid id, Action<Payment> change, CancellationToken cancellationToken)
    {
        var payment = await store.FindAsync(await merchant.RequireIdAsync(), id, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        change(payment);
        // Refused if anyone saved this payment since we read it.
        await store.SaveAsync(cancellationToken);
        return payment.ToDetail();
    }

    // PostgreSQL keeps microseconds, so drop the rest now and reads match responses.
    private DateTimeOffset Now()
    {
        var now = time.GetUtcNow();
        return new DateTimeOffset(now.Ticks - (now.Ticks % TimeSpan.TicksPerMicrosecond), now.Offset);
    }

    public async Task<DashboardSummary> SummarizeAsync(CancellationToken cancellationToken)
    {
        var figures = await store.SummarizeAsync(await merchant.RequireIdAsync(), cancellationToken);

        // Every status appears, including those with no payments.
        var counts = Enum.GetValues<PaymentStatus>().ToDictionary(
            status => status.ToString(), status => figures.CountsByStatus.GetValueOrDefault(status));

        var totals = figures.CapturedByCurrency
            .Select(total => new CurrencyTotal(total.Key, total.Value))
            .ToList();
        if (totals.All(t => t.Currency != SupportedCurrency))
        {
            totals.Add(new CurrencyTotal(SupportedCurrency, 0));
        }

        return new DashboardSummary(
            counts,
            figures.NeedingReconciliation,
            totals.OrderBy(t => t.Currency, StringComparer.Ordinal).ToList());
    }

    private static bool TryParseWholeNumber(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
