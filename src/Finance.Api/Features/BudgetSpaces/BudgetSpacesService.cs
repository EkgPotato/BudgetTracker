using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Finance.Api.Errors;
using Finance.Domain.Entities;
using Finance.Domain.Enums;

namespace Finance.Api.Features.BudgetSpaces;

public sealed class BudgetSpacesService(FinanceDbContext database)
{
    public Task<List<BudgetSpace>> GetSpacesAsync(string ownerId, CancellationToken token)
    {
        return database.BudgetSpaces.AsNoTracking().Include(space => space.Members)
            .Where(space => database.AccessibleSpaces(ownerId).Contains(space.Id))
            .OrderBy(space => space.Name).ToListAsync(token);
    }

    public Task<BudgetSpace> CreateSpaceAsync(string ownerId, BudgetSpaceRequest request, CancellationToken token)
        => database.RunNamedMutationAsync(async () =>
    {
        var name = request.Name!.Trim();
        if (await database.BudgetSpaces.AnyAsync(space => space.OwnerId == ownerId && space.Name == name, token))
            throw new ApiProblemException(StatusCodes.Status409Conflict, "BudgetSpaceNameAlreadyExists");

        var space = new BudgetSpace { OwnerId = ownerId, Name = name };
        space.Members.Add(new BudgetSpaceMember { UserId = ownerId, Role = BudgetSpaceRole.Owner });
        StarterCategories.AddTo(space);
        database.BudgetSpaces.Add(space);
        await database.SaveNamedMutationAsync("BudgetSpaceNameAlreadyExists", token);
        return space;
    }, token);
}
