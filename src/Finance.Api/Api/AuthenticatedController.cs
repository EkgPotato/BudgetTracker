using System.Security.Claims;
using Finance.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Api;

[ApiController]
[Authorize]
public abstract class AuthenticatedController : ControllerBase
{
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")
        ?? throw new ApiProblemException(StatusCodes.Status401Unauthorized, "InvalidToken");
}
