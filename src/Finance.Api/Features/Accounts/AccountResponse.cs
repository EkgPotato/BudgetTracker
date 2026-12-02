using Finance.Domain.Enums;

namespace Finance.Api.Features.Accounts;

public sealed record AccountResponse(
    Guid Id,
    string Name,
    AccountType Type,
    string Currency,
    bool IsActive,
    Guid BudgetSpaceId,
    string BudgetSpaceName,
    decimal Balance,
    string? Description = null);
