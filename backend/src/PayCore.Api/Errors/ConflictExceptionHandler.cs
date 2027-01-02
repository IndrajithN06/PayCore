using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PayCore.Domain.Payments;
using PayCore.Infrastructure.Persistence;

namespace PayCore.Api.Errors;

/// <summary>
/// A command that lost a race, or that the payment's state does not allow, is a
/// conflict for the caller to look at, not a server error.
/// </summary>
public class ConflictExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var title = exception switch
        {
            // The row version changed between reading and saving. Nothing was saved.
            DbUpdateConcurrencyException =>
                "Someone else changed this payment. Reload it and try again.",
            // Two captures raced and the other one posted first. Nothing of ours was saved.
            DbUpdateException
            {
                InnerException: PostgresException { ConstraintName: PayCoreDbContext.LedgerOncePerPayment }
            } => "This payment has already been captured. Reload it.",
            InvalidPaymentTransitionException refused => refused.Message,
            InvalidReleaseTransitionException refused => refused.Message,
            _ => null
        };
        if (title is null)
        {
            return false;
        }

        context.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = title }
        });
    }
}
