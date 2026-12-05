using Finance.Api.Features.BudgetSpaces;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Finance.Api.Errors;
using Finance.Domain.Entities;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Categories;

public sealed class CategoriesService(FinanceDbContext database)
{
    public Task<List<Category>> GetCategoriesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        var spaces = database.ReadableSpaces(ownerId, budgetSpaceId);
        return database.Categories.AsNoTracking().Include(category => category.BudgetSpace)
            .Where(category => spaces.Contains(category.BudgetSpaceId)).OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name).ToListAsync(token);
    }

    public Task<Category?> CreateCategoryAsync(string ownerId, CategoryRequest request, CancellationToken token)
        => database.RunCategoryMutationAsync<Category?>(async () =>
    {
        var validSpace = await database.AccessibleSpaces(ownerId, ownerOnly: true).AnyAsync(id => id == request.BudgetSpaceId, token);
        if (!validSpace) return null;
        if (request.ParentCategoryId is Guid parentId && !await CategoryParentQuery(request, parentId).AnyAsync(token))
            return null;

        var name = request.Name!.Trim();
        await EnsureCategoryNameAvailableAsync(request, name, null, token);
        var category = new Category
        {
            BudgetSpaceId = request.BudgetSpaceId, Name = name, AppliesTo = request.AppliesTo,
            ParentCategoryId = request.ParentCategoryId, SortOrder = request.SortOrder,
            Description = request.Description?.Trim()
        };
        database.Categories.Add(category);
        await database.SaveNamedMutationAsync("CategoryNameAlreadyExists", token);
        return category;
    }, token);

    public Task<Category?> UpdateCategoryAsync(string ownerId, Guid categoryId, CategoryRequest request, CancellationToken token)
        => database.RunCategoryMutationAsync<Category?>(async () =>
    {
        var spaces = database.AccessibleSpaces(ownerId, ownerOnly: true);
        var category = await database.Categories.Include(item => item.BudgetSpace)
            .SingleOrDefaultAsync(item => item.Id == categoryId && spaces.Contains(item.BudgetSpaceId), token);
        if (category is null || category.BudgetSpaceId != request.BudgetSpaceId || categoryId == request.ParentCategoryId) return null;
        if (request.ParentCategoryId is Guid parentId)
        {
            var parent = await CategoryParentQuery(request, parentId).SingleOrDefaultAsync(token);
            if (parent is null) return null;

            // A category cannot be moved below one of its own descendants.
            var visited = new HashSet<Guid> { category.Id };
            var ancestor = parent;
            while (true)
            {
                if (!visited.Add(ancestor.Id)) return null;
                if (ancestor.ParentCategoryId is not Guid ancestorId) break;
                var next = await database.Categories.AsNoTracking().SingleOrDefaultAsync(item =>
                    item.Id == ancestorId && item.BudgetSpaceId == category.BudgetSpaceId, token);
                if (next is null) return null;
                ancestor = next;
            }
        }
        if (category.AppliesTo != request.AppliesTo)
            await EnsureCategoryTypeCompatibleAsync(category.Id, request.AppliesTo, token);

        var name = request.Name!.Trim();
        await EnsureCategoryNameAvailableAsync(request, name, category.Id, token);
        category.Name = name;
        category.AppliesTo = request.AppliesTo;
        category.ParentCategoryId = request.ParentCategoryId;
        category.SortOrder = request.SortOrder;
        category.Description = request.Description?.Trim();
        await database.SaveNamedMutationAsync("CategoryNameAlreadyExists", token);
        return category;
    }, token);

    public Task<CategoryDeleteResult> DeleteCategoryAsync(string ownerId, Guid categoryId, CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
    {
        var spaces = database.AccessibleSpaces(ownerId, ownerOnly: true);
        var category = await database.Categories.Include(item => item.BudgetSpace)
            .SingleOrDefaultAsync(item => item.Id == categoryId && spaces.Contains(item.BudgetSpaceId), token);
        if (category is null) return CategoryDeleteResult.NotFound;
        var all = await database.Categories.Where(item => item.BudgetSpaceId == category.BudgetSpaceId).ToListAsync(token);
        var ids = new HashSet<Guid> { category.Id };
        while (all.Where(item => item.ParentCategoryId is not null && ids.Contains(item.ParentCategoryId.Value))
                   .Select(item => item.Id).Where(ids.Add).Any()) { }
        if (await database.Transactions.AnyAsync(item => item.CategoryId.HasValue && ids.Contains(item.CategoryId.Value), token) ||
            await database.CategoryLimits.AnyAsync(item => ids.Contains(item.CategoryId), token) ||
            await database.RecurringBillRevisions.AnyAsync(item => ids.Contains(item.CategoryId), token))
            return CategoryDeleteResult.InUse;
        database.Categories.RemoveRange(all.Where(item => ids.Contains(item.Id)));
        await database.SaveChangesAsync(token);
        return CategoryDeleteResult.Deleted;
    }, token);

    private IQueryable<Category> CategoryParentQuery(CategoryRequest request, Guid parentId)
        => database.Categories.AsNoTracking().Where(category => category.Id == parentId &&
            category.BudgetSpaceId == request.BudgetSpaceId && category.AppliesTo == request.AppliesTo);

    private async Task EnsureCategoryNameAvailableAsync(CategoryRequest request, string name, Guid? categoryId,
        CancellationToken token)
    {
        var categories = database.Categories.Where(category => category.BudgetSpaceId == request.BudgetSpaceId &&
            category.ParentCategoryId == request.ParentCategoryId && category.Name == name);
        if (request.ParentCategoryId is null)
            categories = categories.Where(category => category.AppliesTo == request.AppliesTo);
        if (categoryId is Guid id) categories = categories.Where(category => category.Id != id);
        if (await categories.AnyAsync(token)) throw new ApiProblemException(409, "CategoryNameAlreadyExists");
    }

    private async Task EnsureCategoryTypeCompatibleAsync(Guid categoryId, TransactionKind kind, CancellationToken token)
    {
        if (await database.Categories.AnyAsync(category => category.ParentCategoryId == categoryId &&
                category.AppliesTo != kind, token) ||
            await database.Transactions.AnyAsync(transaction => transaction.CategoryId == categoryId &&
                transaction.Kind != kind, token) ||
            (kind != TransactionKind.Expense &&
                (await database.CategoryLimits.AnyAsync(limit => limit.CategoryId == categoryId, token) ||
                 await database.RecurringBillRevisions.AnyAsync(bill => bill.CategoryId == categoryId, token))))
            throw new ApiProblemException(409, "CategoryTypeConflict");
    }
}
