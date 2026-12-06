using Finance.Api.Auth;
using Finance.Api.Errors;
using Finance.Api.Features.BudgetSpaces;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.Categories;

[Route(AuthenticatedRoutes.Categories)]
public sealed class CategoriesController(CategoriesService categories, BudgetSpaceAccess access) : AuthenticatedController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryResponse>>> GetCategories([FromQuery] Guid? budgetSpaceId,
        CancellationToken token)
    {
        await access.EnsureReadableAsync(UserId, budgetSpaceId, token);
        var rows = await categories.GetCategoriesAsync(UserId, budgetSpaceId, token);
        return Ok(rows.Select(CategoryResponse.FromCategory).ToList());
    }

    [HttpPost]
    public async Task<ActionResult<CategoryResponse>> CreateCategory(CategoryRequest request, CancellationToken token)
    {
        var category = await categories.CreateCategoryAsync(UserId, request, token);
        return category is null ? NotFound() : Created($"/api/categories/{category.Id}", CategoryResponse.FromCategory(category));
    }

    [HttpPut("{categoryId:guid}")]
    public async Task<ActionResult<CategoryResponse>> UpdateCategory(Guid categoryId, CategoryRequest request,
        CancellationToken token)
    {
        var category = await categories.UpdateCategoryAsync(UserId, categoryId, request, token);
        return category is null ? NotFound() : Ok(CategoryResponse.FromCategory(category));
    }

    [HttpDelete("{categoryId:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid categoryId, CancellationToken token)
        => await categories.DeleteCategoryAsync(UserId, categoryId, token) switch
        {
            CategoryDeleteResult.Deleted => NoContent(),
            CategoryDeleteResult.InUse => throw new ApiProblemException(StatusCodes.Status409Conflict, "CategoryInUse"),
            _ => NotFound(),
        };
}
