using Finance.Localization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Errors;

public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ApiProblemException problem)
            return false;

        context.Response.StatusCode = problem.StatusCode;
        await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = problem.StatusCode,
                Detail = ValidationMessages.Get(problem.MessageKey),
                Extensions = { ["code"] = problem.MessageKey }
            }
        });
        return true;
    }
}
