namespace Finance.Api.Errors;

/// <summary>Defines error codes returned by the API.</summary>
public static class ApiErrorCodes
{
    /// <summary>Indicates that the authenticated identity has no user identifier.</summary>
    public const string MissingUserIdentifier = nameof(MissingUserIdentifier);
}