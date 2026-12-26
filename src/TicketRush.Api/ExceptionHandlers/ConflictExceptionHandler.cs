using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TicketRush.Domain;

namespace TicketRush.Api.ExceptionHandlers;

internal sealed class ConflictExceptionHandler : IExceptionHandler
{
    private const int SqlDeadlockVictim = 1205;

    private readonly IProblemDetailsService _problemDetailsService;

    public ConflictExceptionHandler(IProblemDetailsService problemDetailsService)
    {
        _problemDetailsService = problemDetailsService;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        string? detail = exception switch
        {
            ConflictException conflict => conflict.Message,
            DbUpdateConcurrencyException => "The seat was taken by another request. Please try again.",
            // SQL Server error 1205: this transaction was chosen as a deadlock victim and rolled back.
            // Thrown as-is from queries (our UPDLOCK select), wrapped in DbUpdateException from SaveChanges.
            SqlException { Number: SqlDeadlockVictim }
                or DbUpdateException { InnerException: SqlException { Number: SqlDeadlockVictim } }
                => "The request conflicted with another request (deadlock). Please try again.",
            _ => null
        };

        if (detail is null)
            return false;

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = detail
            }
        });
    }
}
