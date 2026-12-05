using Finance.Api.Errors;
using Finance.Api.Features.BudgetSpaces;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.BudgetPlanning;

public sealed class RecurringBillsService(FinanceDbContext database, BudgetSpaceAccess access, TimeProvider timeProvider)
{
    public async Task<RecurringBillsResponse> ListAsync(string userId, Guid walletId, CancellationToken token)
    {
        await access.EnsureReadableAsync(userId, walletId, token);
        var through = BillSchedule.Today(timeProvider).AddDays(30);
        var revisions = await ReadableRevisions(userId, walletId).AsNoTracking()
            .Include(revision => revision.Bill).Include(revision => revision.Account).Include(revision => revision.Category)
            .ToListAsync(token);
        var decisions = await database.RecurringBillOccurrences.AsNoTracking()
            .Where(item => item.DueOn <= through && ReadableRevisions(userId, walletId)
                .Any(revision => revision.Id == item.RevisionId))
            .ToListAsync(token);

        var rules = revisions.Where(revision => revision.EffectiveUntil is null && !revision.Bill!.IsEnded)
            .OrderBy(revision => revision.Name).Select(revision => new RecurringBillResponse(revision.BillId,
                revision.Name, revision.Amount, revision.AccountId, revision.CategoryId, revision.FirstDueOn,
                revision.Frequency, revision.Bill!.Version)).ToList();

        var occurrences = BillSchedule.PendingDates(revisions, decisions, DateOnly.MinValue, through)
            .Select(item => ToOccurrence(item.Revision, item.DueOn, item.Version))
            .OrderBy(item => item.DueOn).ThenBy(item => item.Name).ToList();
        return new RecurringBillsResponse(rules, occurrences);
    }

    public Task CreateAsync(string userId, Guid walletId, RecurringBillRequest request, CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
        {
            await access.EnsureReadableAsync(userId, walletId, token);
            var today = BillSchedule.Today(timeProvider);
            if (request.FirstDueOn < today) throw InvalidDate();
            await EnsurePayableAsync(walletId, request.AccountId, request.CategoryId, token);
            var bill = new RecurringBill { BudgetSpaceId = walletId };
            database.RecurringBills.Add(bill);
            database.RecurringBillRevisions.Add(CreateRevision(bill.Id, request, today));
            await SaveAsync(token);
            return true;
        }, token);

    public Task UpdateAsync(string userId, Guid walletId, Guid billId, RecurringBillRequest request,
        CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
        {
            var current = await GetEditableRevisionAsync(userId, walletId, billId, request.Version, token);
            await EnsurePayableAsync(walletId, request.AccountId, request.CategoryId, token);
            var effectiveFrom = BillSchedule.Today(timeProvider).AddDays(1);
            CloseRevision(current, effectiveFrom);
            // Release the filtered unique key before inserting the replacement in the same SQL transaction.
            if (database.Database.IsRelational()) await SaveAsync(token);
            database.RecurringBillRevisions.Add(CreateRevision(billId, request, effectiveFrom));
            await SaveAsync(token);
            return true;
        }, token);

    public Task EndAsync(string userId, Guid walletId, Guid billId, Guid version, CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
        {
            var current = await GetEditableRevisionAsync(userId, walletId, billId, version, token);
            current.Bill!.IsEnded = true;
            CloseRevision(current, BillSchedule.Today(timeProvider).AddDays(1));
            await SaveAsync(token);
            return true;
        }, token);

    public Task ResolveAsync(string userId, Guid walletId, Guid billId, DateOnly dueOn, ResolveBillOccurrenceRequest request,
        CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
        {
            await access.EnsureReadableAsync(userId, walletId, token);
            var today = BillSchedule.Today(timeProvider);
            if (request.OccurredOn > today) throw InvalidDate();
            await LockBillAsync(walletId, billId, token);
            var occurrence = await database.RecurringBillOccurrences.Include(item => item.Revision)
                .SingleOrDefaultAsync(item => item.BillId == billId && item.DueOn == dueOn, token);
            if (occurrence is { Status: not BillOccurrenceStatus.Pending })
            {
                if (occurrence.Status != request.Status || occurrence.DecisionVersion != request.Version) throw Conflict();
                // Replays must match the linked expense, which may have been edited since confirmation.
                if (occurrence.Status == BillOccurrenceStatus.Paid && !await database.Transactions.AnyAsync(expense =>
                        expense.Id == occurrence.TransactionId && expense.Amount == request.Amount &&
                        expense.OccurredOn == request.OccurredOn, token))
                    throw Conflict();
                return true;
            }

            if (dueOn > today.AddDays(30)) throw NotFound();
            var revision = occurrence?.Revision ?? await FindDueRevisionAsync(userId, walletId, billId, dueOn, token);
            if (request.Version != (occurrence?.Version ?? revision.Id)) throw Conflict();
            if (occurrence is null)
            {
                occurrence = new RecurringBillOccurrence { BillId = billId, DueOn = dueOn, RevisionId = revision.Id };
                database.RecurringBillOccurrences.Add(occurrence);
            }

            if (request.Status == BillOccurrenceStatus.Paid)
            {
                await EnsurePayableAsync(walletId, revision.AccountId, revision.CategoryId, token);
                var expense = new FinancialTransaction
                {
                    AccountId = revision.AccountId, CategoryId = revision.CategoryId, Kind = TransactionKind.Expense,
                    Amount = request.Amount!.Value, OccurredOn = request.OccurredOn!.Value, Description = revision.Name
                };
                database.Transactions.Add(expense);
                occurrence.TransactionId = expense.Id;
            }

            occurrence.Status = request.Status;
            occurrence.DecisionVersion = request.Version;
            occurrence.Version = Guid.NewGuid();
            await SaveAsync(token);
            return true;
        }, token);

    private IQueryable<RecurringBillRevision> ReadableRevisions(string userId, Guid walletId)
    {
        var spaces = database.AccessibleSpaces(userId);
        return database.RecurringBillRevisions.Where(revision => revision.Bill!.BudgetSpaceId == walletId &&
            spaces.Contains(revision.Bill.BudgetSpaceId));
    }

    private async Task<RecurringBillRevision> FindDueRevisionAsync(string userId, Guid walletId, Guid billId, DateOnly dueOn,
        CancellationToken token)
    {
        var revision = await ReadableRevisions(userId, walletId).SingleOrDefaultAsync(item => item.BillId == billId &&
            item.EffectiveFrom <= dueOn && (item.EffectiveUntil == null || item.EffectiveUntil > dueOn), token);
        if (revision is null || !BillSchedule.DueDates(revision, dueOn, dueOn).Any()) throw NotFound();
        return revision;
    }

    private async Task<RecurringBillRevision> GetEditableRevisionAsync(string userId, Guid walletId, Guid billId,
        Guid? version, CancellationToken token)
    {
        await access.EnsureReadableAsync(userId, walletId, token);
        await LockBillAsync(walletId, billId, token);
        var current = await ReadableRevisions(userId, walletId).Include(revision => revision.Bill)
            .SingleOrDefaultAsync(revision => revision.BillId == billId && revision.EffectiveUntil == null, token);
        if (current is null) throw NotFound();
        if (current.Bill!.Version != version) throw Conflict();
        return current;
    }

    private async Task LockBillAsync(Guid walletId, Guid billId, CancellationToken token)
    {
        // Take the update lock before reading any occurrence so concurrent confirmations can replay the winner's decision.
        var bills = database.Database.IsRelational()
            ? database.RecurringBills.FromSqlInterpolated($"SELECT * FROM [RecurringBills] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {billId} AND [BudgetSpaceId] = {walletId}")
            : database.RecurringBills.Where(bill => bill.Id == billId && bill.BudgetSpaceId == walletId);
        if (await bills.AsNoTracking().SingleOrDefaultAsync(token) is null) throw NotFound();
    }

    private async Task EnsurePayableAsync(Guid walletId, Guid accountId, Guid categoryId, CancellationToken token)
    {
        var accountExists = await database.Accounts.AnyAsync(account => account.BudgetSpaceId == walletId &&
            account.Id == accountId && account.IsActive, token);
        if (!accountExists || !await database.Categories.AnyAsync(category => category.BudgetSpaceId == walletId &&
                category.Id == categoryId && category.IsActive && category.AppliesTo == TransactionKind.Expense, token))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "RecurringBillCannotPay");
    }

    private static RecurringBillRevision CreateRevision(Guid billId, RecurringBillRequest request, DateOnly effectiveFrom)
        => new()
        {
            BillId = billId, Name = request.Name.Trim(), Amount = request.Amount, AccountId = request.AccountId,
            CategoryId = request.CategoryId, FirstDueOn = request.FirstDueOn, EffectiveFrom = effectiveFrom,
            Frequency = request.Frequency
        };

    private static void CloseRevision(RecurringBillRevision revision, DateOnly effectiveUntil)
    {
        revision.EffectiveUntil = effectiveUntil < revision.EffectiveFrom ? revision.EffectiveFrom : effectiveUntil;
        revision.Bill!.Version = Guid.NewGuid();
    }

    private static RecurringBillOccurrenceResponse ToOccurrence(RecurringBillRevision revision, DateOnly dueOn, Guid version)
        => new(revision.BillId, dueOn, revision.Name, revision.Amount, revision.AccountId, revision.CategoryId, version,
            revision.Account is { IsActive: true } && revision.Category is { IsActive: true, AppliesTo: TransactionKind.Expense });

    private async Task SaveAsync(CancellationToken token)
    {
        try { await database.SaveNamedMutationAsync("RecurringBillConflict", token); }
        catch (DbUpdateConcurrencyException exception) { throw Conflict(exception); }
    }

    private static ApiProblemException Conflict(Exception? exception = null) =>
        new(StatusCodes.Status409Conflict, "RecurringBillConflict", exception);
    private static ApiProblemException InvalidDate() => new(StatusCodes.Status400BadRequest, "DateRangeInvalid");
    private static ApiProblemException NotFound() => new(StatusCodes.Status404NotFound, "RecurringBillNotFound");
}
