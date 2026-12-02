using Finance.Domain.Entities;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Categories;

public sealed record CategoryResponse(
    Guid Id,
    Guid BudgetSpaceId,
    Guid? ParentCategoryId,
    string Name,
    TransactionKind AppliesTo,
    int SortOrder,
    bool IsActive,
    string? Description = null)
{
    internal static CategoryResponse FromCategory(Category category) => new(
        category.Id, category.BudgetSpaceId, category.ParentCategoryId, category.Name, category.AppliesTo,
        category.SortOrder, category.IsActive, category.Description);
}
