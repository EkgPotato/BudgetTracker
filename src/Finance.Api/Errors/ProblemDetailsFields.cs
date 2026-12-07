namespace Finance.Api.Errors;

/// <summary>Defines the API problem response format and extension names.</summary>
internal static class ProblemDetailsFields
{
    /// <summary>Identifies the stable application error code extension.</summary>
    public const string Code = "code";

    /// <summary>Identifies the JSON problem response media type.</summary>
    public const string ContentType = "application/problem+json";
}