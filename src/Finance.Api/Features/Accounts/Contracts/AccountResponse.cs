using Finance.Domain.Enums;

namespace Finance.Api.Features.Accounts.Contracts;

/// <summary>Represents account information returned by the API.</summary>
/// <param name="Id">The account identifier.</param>
/// <param name="Name">The account name.</param>
/// <param name="Type">The account type.</param>
/// <param name="Currency">The account currency code.</param>
/// <param name="IsActive">Whether the account is active.</param>
/// <param name="BudgetSpaceId">The identifier of the budget space containing the account.</param>
/// <param name="BudgetSpaceName">The name of the budget space containing the account.</param>
/// <param name="Balance">The balance calculated from the account's transactions.</param>
/// <param name="Description">The optional account description.</param>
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