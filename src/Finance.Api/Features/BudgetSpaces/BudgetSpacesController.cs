using Finance.Api.Auth;
using Finance.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.BudgetSpaces;

[Route(AuthenticatedRoutes.BudgetSpaces)]
public sealed class BudgetSpacesController(BudgetSpacesService budgetSpaces) : AuthenticatedController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BudgetSpaceResponse>>> GetSpaces(CancellationToken token)
    {
        var userId = UserId;
        var spaces = await budgetSpaces.GetSpacesAsync(userId, token);
        return Ok(spaces.Select(space => new BudgetSpaceResponse(space.Id, space.Name, space.IsActive,
            space.Members.Single(member => member.UserId == userId).Role, space.Members.Count > 1)).ToList());
    }

    [HttpPost]
    public async Task<ActionResult<BudgetSpaceResponse>> CreateSpace(BudgetSpaceRequest request, CancellationToken token)
    {
        var space = await budgetSpaces.CreateSpaceAsync(UserId, request, token);
        var response = new BudgetSpaceResponse(space.Id, space.Name, space.IsActive, BudgetSpaceRole.Owner, false);
        return Created($"/api/budget-spaces/{space.Id}", response);
    }
}
