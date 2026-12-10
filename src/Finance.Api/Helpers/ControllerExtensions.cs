using Finance.Api.Errors;
using Finance.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Finance.Api.Helpers;

/// <summary>Provides a common HTTP response for rejected operations in any API controller.</summary>
public static class ControllerExtensions
{
    /// <summary>Returns one localized problem or groups multiple messages by request field.</summary>
    public static ActionResult OperationProblem(this ControllerBase controller, ValidationResult result)
    {
        ArgumentOutOfRangeException.ThrowIfZero(result.Errors.Count);

        if (result.Errors is [var error])
        {
            return controller.Problem(
                detail: ValidationMessages.Get(error.Code),
                statusCode: result.StatusCode,
                extensions: new Dictionary<string, object?> { [ProblemDetailsFields.Code] = error.Code });
        }

        var modelState = new ModelStateDictionary();
        foreach (var (code, field) in result.Errors)
        {
            var key = field
                ?? string.Empty;
            modelState.AddModelError(key, ValidationMessages.Get(code));
        }

        return controller.ValidationProblem(statusCode: result.StatusCode, modelStateDictionary: modelState);
    }
}