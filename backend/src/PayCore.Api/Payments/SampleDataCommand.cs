using Microsoft.EntityFrameworkCore;
using PayCore.Domain.Ledger;
using PayCore.Domain.Payments;
using PayCore.Domain.Merchants;
using PayCore.Infrastructure.Merchants;
using PayCore.Infrastructure.Payments;
using PayCore.Infrastructure.Persistence;

namespace PayCore.Api.Payments;

/// <summary>
/// Run once, on purpose, in Development: <c>seed-sample-data &lt;supabase-user-id&gt;</c>.
/// It creates a clearly named merchant owned by that user, so samples are never
/// visible to anyone else, and running it again changes nothing.
/// </summary>
public static class SampleDataCommand
{
    public const string Name = "seed-sample-data";

    public const string MerchantName = "Development Sample Merchant";

    public static async Task<string> RunAsync(IServiceProvider services, Guid userId)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var merchants = provider.GetRequiredService<IMerchantStore>();
        var time = provider.GetRequiredService<TimeProvider>();
        var db = provider.GetRequiredService<PayCoreDbContext>();

        var membership = await merchants.FindMembershipAsync(userId, CancellationToken.None);
        if (membership is not null && membership.MerchantName != MerchantName)
        {
            return $"That user already belongs to '{membership.MerchantName}'. Seed before onboarding, "
                + "using a separate development account.";
        }

        // All of it or none of it, so a failed run can simply be repeated.
        await using var transaction = await db.Database.BeginTransactionAsync();

        Guid merchantId;
        if (membership is null)
        {
            var merchant = Merchant.Create(MerchantName, time.GetUtcNow());
            var owner = MerchantUser.Create(merchant.Id, userId, MerchantRole.Owner, time.GetUtcNow());
            await merchants.TryCreateAsync(merchant, owner, CancellationToken.None);
            merchantId = merchant.Id;
        }
        else
        {
            merchantId = membership.MerchantId;
        }

        var store = provider.GetRequiredService<IPaymentStore>();
        var existing = await store.ListAsync(merchantId, null, 1, 1, CancellationToken.None);
        if (existing.Total > 0)
        {
            return $"'{MerchantName}' already has {existing.Total} payments. Nothing was added.";
        }

        var samples = SampleData.Build(time);
        foreach (var payment in samples)
        {
            var captured = payment.CaptureAttempts.SingleOrDefault(
                a => a.Status == AttemptStatus.Succeeded && payment.AmountCaptured > 0);
            if (captured is not null)
            {
                store.AddPosting(LedgerTransaction.ForCapture(
                    merchantId, payment.Id, captured.Reference, payment.AmountCaptured, payment.Currency,
                    captured.ResolvedAt!.Value));
            }

            // One save writes the payment and its posting.
            await store.AddAsync(merchantId, payment, CancellationToken.None);
        }

        await transaction.CommitAsync();
        return $"Added {samples.Count} sample payments to '{MerchantName}'.";
    }
}
