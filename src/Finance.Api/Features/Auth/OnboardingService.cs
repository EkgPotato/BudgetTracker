using Finance.Api.Features.Auth.Contracts;
using Finance.Api.Features.BudgetSpaces;
using Finance.Api.Errors;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.Auth;

public sealed class OnboardingService(FinanceDbContext database) : IOnboardingService
{
    public async Task CompleteAsync(FinanceUser user, CompleteOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        if (user.OnboardingCompleted) return;

        try
        {
            await SaveOnboardingAsync(user, request, cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ApiProblemException(StatusCodes.Status409Conflict, "OperationFailed", exception);
        }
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

            StarterCategories.AddTo(budgetSpace);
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
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        await database.SaveChangesAsync(cancellationToken);
    }
}
