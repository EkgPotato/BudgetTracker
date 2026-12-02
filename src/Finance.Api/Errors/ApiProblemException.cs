namespace Finance.Api.Errors;

public sealed class ApiProblemException(int statusCode, string messageKey, Exception? innerException = null)
    : Exception(messageKey, innerException)
{
    public int StatusCode { get; } = statusCode;
    public string MessageKey { get; } = messageKey;
}
