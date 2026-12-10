namespace Finance.Api.Errors;

/// <summary>Describes the outcome of an operation check and all validation errors.</summary>
public sealed class ValidationResult
{
    private ValidationResult(int statusCode, IReadOnlyList<(string Code, string? Field)> errors)
    {
        Errors = errors;
        StatusCode = statusCode;
    }

    /// <summary>Gets the message codes and the request fields they apply to, if any.</summary>
    public IReadOnlyList<(string Code, string? Field)> Errors { get; }

    /// <summary>Gets whether validation completed without errors.</summary>
    public bool IsSuccess => Errors.Count == 0;

    /// <summary>Gets the HTTP status associated with the validation outcome.</summary>
    public int StatusCode { get; }

    /// <summary>Represents a successful check without errors.</summary>
    public static ValidationResult Success { get; } = new(StatusCodes.Status200OK, []);

    /// <summary>Reports a single error that applies to the whole operation.</summary>
    public static ValidationResult Failure(int statusCode, string code) => new(statusCode, [(code, null)]);

    /// <summary>Returns success for an empty list or a rejection containing all collected errors.</summary>
    public static ValidationResult FromErrors(int statusCode, IReadOnlyList<(string Code, string? Field)> errors)
    {
        return errors.Count == 0 ? Success : new ValidationResult(statusCode, [.. errors]);
    }
}