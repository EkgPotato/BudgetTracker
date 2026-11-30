using Finance.Domain.Entities;
using Finance.Domain.Enums;

namespace Finance.Tests;

internal static class BudgetSpaceFixture
{
    public static BudgetSpace Create(string ownerId, string name)
    {
        var space = new BudgetSpace { OwnerId = ownerId, Name = name };
        space.Members.Add(new BudgetSpaceMember { BudgetSpaceId = space.Id, UserId = ownerId, Role = BudgetSpaceRole.Owner });
        return space;
    }
}
