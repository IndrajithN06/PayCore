using System.Text;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using PayCore.Api.Auth;
using PayCore.Infrastructure.Banking;

namespace PayCore.Api.Payments;

public static class PaymentEndpoints
{
    private const string IdempotencyHeader = "Idempotency-Key";

    public static void MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        var payments = app.MapGroup("/api/payments").WithTags("Payments")
            .RequireAuthorization(MerchantPolicies.Read);

        // The query values arrive as text so that a bad one gets our error message.
        payments.MapGet("", async (
                PaymentService service, string? status, string? page, string? pageSize,
                CancellationToken cancellationToken) =>
            {
                var errors = PaymentService.Validate(status, page, pageSize, out var query);

                return errors.Count > 0
                    ? Results.ValidationProblem(errors)
                    : Results.Ok(await service.ListAsync(query, cancellationToken));
            })
            .Produces<PaymentList>()
            .ProducesValidationProblem();

        payments.MapPost("", async (
                PaymentService service, CreatePaymentRequest request, HttpContext context,
                IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
            {
                var errors = PaymentService.Validate(request);
                var header = context.Request.Headers[IdempotencyHeader];
                if (header.Count != 1 || !PaymentService.IsValidKey(header[0]))
                {
                    errors[IdempotencyHeader] =
                        ["Send one Idempotency-Key of 1 to 128 characters, without spaces."];
                }

                if (errors.Count > 0)
                {
                    return Results.ValidationProblem(errors);
                }

                var result = await service.CreateAsync(
                    request, header[0]!, json.Value.SerializerOptions, cancellationToken);
                if (result is not CreateResult.Answer answer)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status422UnprocessableEntity,
                        type: "idempotency-key-reused",
                        title: "This Idempotency-Key was already used for a different request.");
                }

                context.Response.Headers.Location = $"/api/payments/{answer.Record.PaymentId}";
                if (answer.Replayed)
                {
                    context.Response.Headers["Idempotency-Replayed"] = "true";
                }

                return Results.Content(
                    answer.Record.ResponseBody, "application/json; charset=utf-8", Encoding.UTF8,
                    answer.Record.ResponseStatus);
            })
            .RequireAuthorization(MerchantPolicies.Write)
            .Produces<PaymentSummary>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // Money commands against the mock bank. A repeat is refused by the payment's state.
        payments.MapPost("/{id:guid}/authorize", async (
                PaymentService service, Guid id, AuthorizeRequest request, CancellationToken cancellationToken) =>
            {
                if (!MockBank.IsKnownToken(request.CardToken))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["cardToken"] = [$"Use {MockBank.ApproveToken} or {MockBank.DeclineToken}."]
                    });
                }

                return Found(await service.AuthorizeAsync(id, request.CardToken!, cancellationToken));
            })
            .RequireAuthorization(MerchantPolicies.Write)
            .Produces<PaymentDetail>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        payments.MapPost("/{id:guid}/void", async (
                PaymentService service, Guid id, CancellationToken cancellationToken) =>
                Found(await service.VoidAsync(id, cancellationToken)))
            .RequireAuthorization(MerchantPolicies.Write)
            .Produces<PaymentDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        payments.MapPost("/{id:guid}/capture", async (
                PaymentService service, Guid id, CaptureRequest request, CancellationToken cancellationToken) =>
            {
                if (request.Amount is null or < 1)
                {
                    return AmountProblem("Amount must be a whole number of paise, at least 1.");
                }

                return await service.CaptureAsync(id, request.Amount.Value, cancellationToken) switch
                {
                    CaptureResult.Captured captured => Results.Ok(captured.Payment),
                    CaptureResult.MoreThanHeld over =>
                        AmountProblem($"At most {over.Held} paise are authorized."),
                    _ => Found(null)
                };
            })
            .RequireAuthorization(MerchantPolicies.Write)
            .Produces<PaymentDetail>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        payments.MapGet("/{id:guid}/ledger", async (
                PaymentService service, Guid id, CancellationToken cancellationToken) =>
            {
                var postings = await service.LedgerAsync(id, cancellationToken);
                return postings is null ? Found(null) : Results.Ok(postings);
            })
            .Produces<IReadOnlyList<LedgerTransactionResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        payments.MapGet("/{id:guid}", async (PaymentService service, Guid id, CancellationToken cancellationToken) =>
            {
                return Found(await service.FindAsync(id, cancellationToken));
            })
            .Produces<PaymentDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static IResult AmountProblem(string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { ["amount"] = [message] });

    private static IResult Found(PaymentDetail? payment) =>
        payment is null
            ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Payment not found.")
            : Results.Ok(payment);
}
