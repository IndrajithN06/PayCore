using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using PayCore.Api.Auth;
using PayCore.Api.Dashboard;
using PayCore.Api.Errors;
using PayCore.Api.Health;
using PayCore.Api.Merchants;
using PayCore.Api.Payments;
using PayCore.Api.Persistence;
using PayCore.Api.Security;
using PayCore.Infrastructure.Banking;
using PayCore.Infrastructure.Merchants;
using PayCore.Infrastructure.Payments;
using PayCore.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = SecurityHeaders.MaxRequestBodyBytes;
});

// Read first, so a missing setting stops startup with a message that says what to do.
var supabase = SupabaseSettings.Read(builder.Configuration, builder.Environment.IsDevelopment());
var database = SupabaseSettings.Required(
    builder.Configuration, "ConnectionStrings:PayCore", "ConnectionStrings__PayCore");
LocalDatabaseGuard.Check(
    database,
    builder.Environment.IsDevelopment(),
    builder.Configuration.GetValue<bool>(LocalDatabaseGuard.OverrideSetting));

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
// A simulation, not a real provider.
builder.Services.AddSingleton<MockBank>();
// Otherwise Development turns an unreadable request into a 500 instead of a 400.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddDbContext<PayCoreDbContext>(options => PostgresOptions.Apply(options, database));
builder.Services.AddScoped<IPaymentStore, PostgresPaymentStore>();
builder.Services.AddScoped<IMerchantStore, PostgresMerchantStore>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<PaymentService>();

builder.Services.AddSupabaseAuthentication(supabase);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentMerchant>();
builder.Services.AddScoped<IAuthorizationHandler, MerchantRoleHandler>();
builder.Services.AddAuthorization(MerchantPolicies.Configure);
builder.Services.AddApiRateLimiting();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", timeout: TimeSpan.FromSeconds(5));

var app = builder.Build();

if (args is [SampleDataCommand.Name, .. var rest])
{
    if (!app.Environment.IsDevelopment() || rest is not [var id] || !Guid.TryParse(id, out var userId))
    {
        Console.Error.WriteLine($"Usage, in Development only: {SampleDataCommand.Name} <supabase-user-id>");
        return 1;
    }

    Console.WriteLine(await SampleDataCommand.RunAsync(app.Services, userId));
    return 0;
}

// Order matters. The proxy headers come first, so everything after sees the real caller.
app.UseProxyHeaders();
app.UseSecurityHeaders();
// Turns unexpected exceptions and empty error responses into ProblemDetails.
app.UseExceptionHandler();
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
{
    // Tells browsers to use only HTTPS from now on.
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseAuthentication();
// After authentication, so it can count per user; before authorization, so
// rejected requests are counted too.
app.UseRateLimiter();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

// "Is the process alive?" Hosts poll this often, so it touches nothing.
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous().DisableRateLimiting();
// "Can it serve requests?" This one reads the database.
app.MapHealthChecks("/health/ready").AllowAnonymous().WithMetadata(new HttpMethodMetadata(["GET"]));
app.MapMerchantEndpoints();
app.MapPaymentEndpoints();
app.MapDashboardEndpoints();

app.Run();
return 0;
