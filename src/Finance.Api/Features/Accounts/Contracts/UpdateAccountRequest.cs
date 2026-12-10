using Finance.Domain.Enums;

namespace Finance.Api.Features.Accounts.Contracts;

/// <summary>Contains the editable properties of an existing account.</summary>
/// <param name="BudgetSpaceId">The budget space that owns the account.</param>
/// <param name="Name">The account name.</param>
/// <param name="Type">The account type.</param>
/// <param name="Description">The optional account description.</param>
public sealed record UpdateAccountRequest(
    Guid BudgetSpaceId,
    string? Name,
    AccountType Type,
    string? Description = null);