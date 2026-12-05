using Finance.Domain.Entities;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Transactions;

public sealed record TransactionResponse(
    Guid Id,
    TransactionKind Kind,
    decimal Amount,
    DateOnly OccurredOn,
    string? Description,
    Guid AccountId,
    string AccountName,
    Guid? CategoryId,
    string? CategoryName,
    string? ParentCategoryName = null,
    Guid Version = default,
    bool CanDuplicateTransfer = false)
{
    internal static TransactionResponse FromTransaction(FinancialTransaction item)
        => new(item.Id, item.Kind, item.Amount, item.OccurredOn, item.Description, item.AccountId,
            item.Account?.Name ?? string.Empty, item.CategoryId, item.Category?.Name,
            item.Category?.ParentCategory?.Name, item.Version);
}
