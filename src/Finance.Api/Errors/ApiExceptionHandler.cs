using Finance.Localization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Errors;

/// <summary>Converts application problem exceptions into HTTP problem responses.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ApiProblemException problem)
        {
            return false;
        }

        context.Response.StatusCode = problem.StatusCode;
        var details = new ProblemDetails
        {
            Status = problem.StatusCode,
            Detail = ValidationMessages.Get(problem.MessageKey),
            Extensions = { [ProblemDetailsFields.Code] = problem.MessageKey }
        };

        var written = await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = details
        });

        if (!written)
        {
            await context.Response.WriteAsJsonAsync(details, options: null, contentType: ProblemDetailsFields.ContentType,
                cancellationToken: cancellationToken);
        }

        return true;
    }
}