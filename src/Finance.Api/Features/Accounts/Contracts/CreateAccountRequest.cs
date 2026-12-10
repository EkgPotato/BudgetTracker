using Finance.Domain.Enums;

namespace Finance.Api.Features.Accounts.Contracts;

/// <summary>Contains the data required to create an account and its optional opening balance.</summary>
/// <param name="BudgetSpaceId">The budget space that owns the account.</param>
/// <param name="Name">The account name.</param>
/// <param name="Type">The account type.</param>
/// <param name="OpeningBalance">The optional initial balance.</param>
/// <param name="OpeningBalanceDate">The optional date of the opening balance.</param>
/// <param name="Description">The optional account description.</param>
public sealed record CreateAccountRequest(
    Guid BudgetSpaceId,
    string? Name,
    AccountType Type,
    decimal? OpeningBalance,
    DateOnly? OpeningBalanceDate,
    string? Description = null);