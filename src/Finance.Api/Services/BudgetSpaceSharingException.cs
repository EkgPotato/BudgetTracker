using Finance.Localization;

namespace Finance.Api.Services;

public sealed class BudgetSpaceSharingException(int statusCode, string messageKey)
    : Exception(ValidationMessages.Get(messageKey))
{
    public int StatusCode { get; } = statusCode;
}
