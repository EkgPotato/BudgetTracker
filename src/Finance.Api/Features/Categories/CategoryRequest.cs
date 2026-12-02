using System.ComponentModel.DataAnnotations;
using Finance.Api.Validators;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Categories;

public sealed record CategoryRequest(
    Guid BudgetSpaceId,
    string? Name,
    TransactionKind AppliesTo,
    Guid? ParentCategoryId,
    int SortOrder,
    string? Description = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!InputLimits.IsValidName(Name) || Description?.Length > InputLimits.DescriptionLength ||
                AppliesTo is not (TransactionKind.Income or TransactionKind.Expense))
            yield return InputLimits.Error("category", "CategoryInvalid");
    }
}
