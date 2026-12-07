namespace Finance.Api.Errors;

/// <summary>Represents an API error with an HTTP status and a message key.</summary>
public sealed class ApiProblemException(int statusCode, string messageKey, Exception? innerException = null)
    : Exception(messageKey, innerException)
{
    /// <summary>Gets the key used to identify and localize the error.</summary>
    public string MessageKey { get; } = messageKey;

    /// <summary>Gets the HTTP status code associated with the error.</summary>
    public int StatusCode { get; } = statusCode;
}