using System.Security.Claims;
using Finance.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Auth;

/// <summary>Provides authentication and the current user identifier to API controllers.</summary>
[ApiController]
[Authorize]
public abstract class AuthenticatedController : ControllerBase
{
    /// <summary>Gets the current user's identifier or raises an unauthorized API error when it is missing.</summary>
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new ApiProblemException(StatusCodes.Status401Unauthorized, ApiErrorCodes.MissingUserIdentifier);
}