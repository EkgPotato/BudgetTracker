using System.ComponentModel.DataAnnotations;
using Finance.Api.Validators;
namespace Finance.Api.Features.BudgetSpaces;

public sealed record BudgetSpaceRequest(string? Name) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!InputLimits.IsValidName(Name))
            yield return InputLimits.Error("name", "NameRequired");
    }
}
