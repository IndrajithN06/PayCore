using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using PayCore.Domain.Merchants;
using PayCore.Domain.Payments;
using PayCore.Infrastructure.Payments;
using PayCore.Infrastructure.Persistence;

namespace PayCore.Api.Tests;

/// <summary>
/// Runs the real API inside the test process, against its own fresh database.
/// Unless a test says otherwise, requests come from the owner of one merchant.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset Noon = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    private readonly string _environment;
    private readonly IPaymentStore? _store;

    /// <summary>Extra settings for one test, set before the first request.</summary>
    public Dictionary<string, string> Settings { get; } = [];

    public ApiFactory(
        PostgresFixture postgres,
        string environment = "Testing",
        IPaymentStore? store = null,
        string? database = null)
    {
        Postgres = postgres;
        _environment = environment;
        _store = store;
        Database = database ?? postgres.CreateDatabase();

        if (database is null)
        {
            MerchantId = AddMerchant("Test Merchant", OwnerId);
        }
    }

    public PostgresFixture Postgres { get; }

    public string Database { get; }

    public Guid OwnerId { get; init; } = Guid.NewGuid();

    /// <summary>The default caller's merchant.</summary>
    public Guid MerchantId { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        builder.UseSetting("Supabase:Url", TestTokens.ProjectUrl);
        builder.UseSetting("ConnectionStrings:PayCore", Postgres.AppConnection(Database));
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IDocumentRetriever>(new TestTokens.Jwks());
            if (_store is not null)
            {
                services.AddSingleton(_store);
            }
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Authorization = Bearer(TestTokens.For(OwnerId));
    }

    public static AuthenticationHeaderValue Bearer(string token) => new("Bearer", token);

    public HttpClient ClientFor(Guid userId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = Bearer(TestTokens.For(userId));
        return client;
    }

    public HttpClient AnonymousClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        return client;
    }

    /// <summary>A database context as the owner, bypassing the API, to arrange and to check.</summary>
    public PayCoreDbContext Db()
    {
        var options = new DbContextOptionsBuilder<PayCoreDbContext>();
        PostgresOptions.Apply(options, Postgres.OwnerConnection(Database));
        return new PayCoreDbContext(options.Options);
    }

    public Guid AddMerchant(string name, Guid userId, MerchantRole role = MerchantRole.Owner)
    {
        using var db = Db();
        var merchant = Merchant.Create(name, Noon);
        db.Merchants.Add(merchant);
        db.MerchantUsers.Add(MerchantUser.Create(merchant.Id, userId, role, Noon));
        db.SaveChangesAsync().GetAwaiter().GetResult();
        return merchant.Id;
    }

    public void AddMember(Guid merchantId, Guid userId, MerchantRole role)
    {
        using var db = Db();
        db.MerchantUsers.Add(MerchantUser.Create(merchantId, userId, role, Noon));
        db.SaveChangesAsync().GetAwaiter().GetResult();
    }

    public Payment Add(int minute = 0, Action<Payment>? arrange = null, Guid? merchantId = null)
    {
        var payment = Payment.Create(Guid.NewGuid(), 2_000_00, "INR", Noon.AddMinutes(minute));
        arrange?.Invoke(payment);
        Save(payment, merchantId);
        return payment;
    }

    public void Save(Payment payment, Guid? merchantId = null)
    {
        using var db = Db();
        new PostgresPaymentStore(db)
            .AddAsync(merchantId ?? MerchantId, payment, CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>Loads a payment from the database, changes it through the domain and saves it.</summary>
    public void Update(Guid id, Action<Payment> change)
    {
        using var db = Db();
        var store = new PostgresPaymentStore(db);
        var payment = store.FindAsync(MerchantId, id, CancellationToken.None).GetAwaiter().GetResult()!;
        change(payment);
        store.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public List<Payment> All()
    {
        using var db = Db();
        return db.Payments
            .Include(p => p.CaptureAttempts)
            .AsNoTracking()
            .ToList();
    }
}

internal static class Http
{
    public static async Task<JsonElement> GetJson(
        this HttpClient client, string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(expected == response.StatusCode, $"{url} returned {response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    public static Guid[] Ids(this JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToArray();

    public static string[] Names(this JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order().ToArray();
}
