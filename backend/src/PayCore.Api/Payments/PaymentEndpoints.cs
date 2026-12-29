using PayCore.Api.Auth;

namespace PayCore.Api.Payments;

public static class PaymentEndpoints
{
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
                PaymentService service, CreatePaymentRequest request, CancellationToken cancellationToken) =>
            {
                var errors = PaymentService.Validate(request);
                if (errors.Count > 0)
                {
                    return Results.ValidationProblem(errors);
                }

                var payment = await service.CreateAsync(request, cancellationToken);
                return Results.Created($"/api/payments/{payment.Id}", payment);
            })
            .RequireAuthorization(MerchantPolicies.Write)
            .Produces<PaymentSummary>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        payments.MapGet("/{id:guid}", async (PaymentService service, Guid id, CancellationToken cancellationToken) =>
            {
                var payment = await service.FindAsync(id, cancellationToken);

                return payment is null
                    ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Payment not found.")
                    : Results.Ok(payment);
            })
            .Produces<PaymentDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
