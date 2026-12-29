using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using PayCore.Api.Auth;
using PayCore.Api.Dashboard;
using PayCore.Api.Merchants;
using PayCore.Api.Payments;
using PayCore.Infrastructure.Merchants;
using PayCore.Infrastructure.Payments;
using PayCore.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Read first, so a missing setting stops startup with a message that says what to do.
var supabase = SupabaseSettings.Read(builder.Configuration, builder.Environment.IsDevelopment());
var database = SupabaseSettings.Required(
    builder.Configuration, "ConnectionStrings:PayCore", "ConnectionStrings__PayCore");

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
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

// Turns unexpected exceptions and empty error responses into ProblemDetails.
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapMerchantEndpoints();
app.MapPaymentEndpoints();
app.MapDashboardEndpoints();

app.Run();
return 0;
