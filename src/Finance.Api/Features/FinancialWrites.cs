using System.Data;
using Finance.Api.Errors;
using Finance.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features;

internal static class FinancialWrites
{
    private static readonly SemaphoreSlim InMemoryMutationLock = new(1, 1);

    public static Task<TResult> RunNamedMutationAsync<TResult>(this FinanceDbContext database,
        Func<Task<TResult>> action, CancellationToken token)
        => database.Database.IsRelational() ? action() : RunInMemoryAsync(action, token);

    public static async Task SaveNamedMutationAsync(this FinanceDbContext database, string conflictCode,
        CancellationToken token)
    {
        try
        {
            await database.SaveChangesAsync(token);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ApiProblemException(StatusCodes.Status409Conflict, conflictCode, exception);
        }
    }

    public static async Task<TResult> RunCategoryMutationAsync<TResult>(this FinanceDbContext database,
        Func<Task<TResult>> action, CancellationToken token)
    {
        if (!database.Database.IsRelational())
            return await RunInMemoryAsync(action, token);

        try
        {
            // Hold the validation reads until the related category or transaction has been saved.
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            var result = await action();
            await transaction.CommitAsync(token);
            return result;
        }
        catch (Exception exception) when (IsSqlDeadlock(exception))
        {
            throw new ApiProblemException(StatusCodes.Status409Conflict, "CategoryConcurrentChange", exception);
        }
    }

    private static bool IsSqlDeadlock(Exception? exception)
    {
        for (var cause = exception; cause is not null; cause = cause.InnerException)
            if (cause is SqlException { Number: 1205 }) return true;
        return false;
    }

    private static async Task<TResult> RunInMemoryAsync<TResult>(Func<Task<TResult>> action, CancellationToken token)
    {
        await InMemoryMutationLock.WaitAsync(token);
        try
        {
            return await action();
        }
        finally
        {
            InMemoryMutationLock.Release();
        }
    }
}
