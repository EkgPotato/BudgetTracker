using Finance.Api.Contracts.Auth;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Services;

public sealed class OnboardingService(FinanceDbContext database) : IOnboardingService
{
    public async Task CompleteAsync(FinanceUser user, CompleteOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        if (user.OnboardingCompleted) return;

        if (!database.Database.IsRelational())
        {
            await SaveOnboardingAsync(user, request, cancellationToken);
            return;
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await SaveOnboardingAsync(user, request, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task SaveOnboardingAsync(FinanceUser user, CompleteOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        var existingAccount = await database.Accounts.AnyAsync(account =>
            account.BudgetSpace!.OwnerId == user.Id && account.BudgetSpace.Members.Any(member =>
                member.UserId == user.Id && member.Role == BudgetSpaceRole.Owner), cancellationToken);

        if (!existingAccount)
        {
            var budgetSpace = new BudgetSpace
            {
                OwnerId = user.Id,
                Name = request.BudgetSpaceName!.Trim()
            };
            budgetSpace.Members.Add(new BudgetSpaceMember
            {
                BudgetSpaceId = budgetSpace.Id,
                UserId = user.Id,
                Role = BudgetSpaceRole.Owner
            });
            var account = new Account
            {
                BudgetSpace = budgetSpace,
                Name = request.AccountName!.Trim(),
                Type = request.AccountType
            };

            database.BudgetSpaces.Add(budgetSpace);
            database.Accounts.Add(account);
            if (request.OpeningBalance > 0)
                database.Transactions.Add(new FinancialTransaction
                {
                    Account = account,
                    Amount = request.OpeningBalance,
                    Kind = TransactionKind.OpeningBalance,
                    OccurredOn = DateOnly.FromDateTime(DateTime.Today),
                    Description = "Opening balance"
                });
        }

        user.DisplayName = request.DisplayName!.Trim();
        user.OnboardingCompleted = true;
        await database.SaveChangesAsync(cancellationToken);
    }
}
