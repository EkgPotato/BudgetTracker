using Finance.Api.Errors;
using Finance.Api.Features.BudgetSpaces;
using Finance.Api.Features.Transactions;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.BudgetPlanning;

public sealed class CategoryLimitsService(FinanceDbContext database, IBudgetSpaceAccess access)
{
    public async Task<IReadOnlyList<CategoryLimitResponse>> ListAsync(string userId, Guid walletId, DateOnly month,
        CancellationToken token)
    {
        await access.EnsureReadableAsync(userId, walletId, token);
        var spaces = database.AccessibleSpaces(userId);
        var limits = await ForMonth(walletId, month).AsNoTracking().Where(limit => spaces.Contains(limit.BudgetSpaceId))
            .Include(limit => limit.Category)
            .OrderBy(limit => limit.Category!.SortOrder).ThenBy(limit => limit.Category!.Name).ToListAsync(token);
        if (limits.Count == 0) return [];

        var categories = await database.Categories.Where(category => category.BudgetSpaceId == walletId)
            .Select(category => new { category.Id, category.ParentCategoryId }).ToDictionaryAsync(category => category.Id,
                category => category.ParentCategoryId, token);
        var nextMonth = month.AddMonths(1);
        var spending = await database.ReadableTransactions(userId, walletId)
            .Where(item => item.Kind == TransactionKind.Expense && item.CategoryId.HasValue &&
                item.OccurredOn >= month && item.OccurredOn < nextMonth)
            .GroupBy(item => item.CategoryId!.Value)
            .Select(group => new { CategoryId = group.Key, Amount = group.Sum(item => item.Amount) })
            .ToListAsync(token);

        var spendingByCategory = new Dictionary<Guid, decimal>();
        foreach (var total in spending)
        {
            var visited = new HashSet<Guid>();
            for (Guid? categoryId = total.CategoryId; categoryId is Guid id && visited.Add(id) &&
                categories.TryGetValue(id, out var parentId); categoryId = parentId)
                spendingByCategory[id] = spendingByCategory.GetValueOrDefault(id) + total.Amount;
        }

        return limits.Select(limit =>
        {
            var spent = spendingByCategory.GetValueOrDefault(limit.CategoryId);
            return new CategoryLimitResponse(limit.CategoryId, limit.Category!.Name, limit.Planned, spent,
                limit.Planned - spent, limit.Version, limit.Description);
        }).ToList();
    }

    public Task SaveAsync(string userId, Guid walletId, Guid categoryId, DateOnly month, CategoryLimitRequest request,
        CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
        {
            await access.EnsureReadableAsync(userId, walletId, token);
            if (!await database.Categories.AnyAsync(category => category.Id == categoryId &&
                    category.BudgetSpaceId == walletId && category.IsActive && category.AppliesTo == TransactionKind.Expense, token))
                throw new ApiProblemException(StatusCodes.Status404NotFound, "CategoryInvalid");

            var limit = await ForMonth(walletId, month).SingleOrDefaultAsync(item => item.CategoryId == categoryId, token);
            if (limit?.Version != request.Version) throw Conflict();
            var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            if (limit is null)
                database.CategoryLimits.Add(new CategoryLimit
                {
                    BudgetSpaceId = walletId, CategoryId = categoryId, Month = month, Planned = request.Planned,
                    Description = description
                });
            else
            {
                limit.Planned = request.Planned;
                if (request.Description is not null) limit.Description = description;
                limit.Version = Guid.NewGuid();
            }
            await SaveChangesAsync(token);
            return true;
        }, token);

    public Task RemoveAsync(string userId, Guid walletId, Guid categoryId, DateOnly month, Guid version,
        CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
        {
            await access.EnsureReadableAsync(userId, walletId, token);
            var limit = await ForMonth(walletId, month).SingleOrDefaultAsync(item => item.CategoryId == categoryId, token);
            if (limit is null || limit.Version != version) throw Conflict();
            database.CategoryLimits.Remove(limit);
            await SaveChangesAsync(token);
            return true;
        }, token);

    public Task CopyFromPreviousAsync(string userId, Guid walletId, DateOnly month, CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
        {
            await access.EnsureReadableAsync(userId, walletId, token);
            var existing = ForMonth(walletId, month).Select(limit => limit.CategoryId);
            var previous = await ForMonth(walletId, month.AddMonths(-1)).AsNoTracking().Where(limit =>
                !existing.Contains(limit.CategoryId) && limit.Category!.IsActive).ToListAsync(token);
            database.CategoryLimits.AddRange(previous.Select(limit => new CategoryLimit
            {
                BudgetSpaceId = walletId, CategoryId = limit.CategoryId, Month = month, Planned = limit.Planned,
                Description = limit.Description
            }));
            await SaveChangesAsync(token);
            return true;
        }, token);

    private IQueryable<CategoryLimit> ForMonth(Guid walletId, DateOnly month) =>
        database.CategoryLimits.Where(limit => limit.BudgetSpaceId == walletId && limit.Month == month);

    private async Task SaveChangesAsync(CancellationToken token)
    {
        try { await database.SaveNamedMutationAsync("CategoryLimitConflict", token); }
        catch (DbUpdateConcurrencyException exception)
        {
            throw Conflict(exception);
        }
    }

    private static ApiProblemException Conflict(Exception? exception = null) =>
        new(StatusCodes.Status409Conflict, "CategoryLimitConflict", exception);
}