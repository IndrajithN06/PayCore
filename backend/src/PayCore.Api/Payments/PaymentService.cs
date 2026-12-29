using System.Globalization;
using PayCore.Api.Auth;
using PayCore.Api.Dashboard;
using PayCore.Domain.Payments;
using PayCore.Infrastructure.Payments;

namespace PayCore.Api.Payments;

public class PaymentService(IPaymentStore store, CurrentMerchant merchant, TimeProvider time)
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

    /// <summary>
    /// Records a new payment. No money moves. There is no idempotency yet, so
    /// sending the same request twice creates two payments.
    /// </summary>
    public async Task<PaymentSummary> CreateAsync(
        CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        // PostgreSQL keeps microseconds, so drop the rest now and reads match this response.
        var now = time.GetUtcNow();
        var createdAt = new DateTimeOffset(now.Ticks - (now.Ticks % TimeSpan.TicksPerMicrosecond), now.Offset);

        var payment = Payment.Create(
            request.OrderId!.Value, request.Amount!.Value, request.Currency!, createdAt);
        await store.AddAsync(await merchant.RequireIdAsync(), payment, cancellationToken);

        return payment.ToSummary();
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
