using Finance.Domain.Enums;

namespace Finance.Api.Features.Auth.Contracts;

public sealed record CompleteOnboardingRequest(
    string? DisplayName,
    string? BudgetSpaceName,
    string? AccountName,
    AccountType AccountType,
    decimal OpeningBalance);
