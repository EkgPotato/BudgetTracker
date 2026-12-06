using System.Security.Claims;
using Finance.Api.Auth;
using Finance.Api.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Finance.Tests.Auth;

public sealed class AuthenticatedController_UserId
{
    private const string ExpectedUserId = nameof(ExpectedUserId);

    [Fact]
    public void UserId_ShouldReturnIdentifier_WhenNameIdentifierClaimExists()
    {
        // Arrange
        var controller = CreateController(new Claim(ClaimTypes.NameIdentifier, ExpectedUserId));

        // Act
        var userId = controller.GetUserId();

        // Assert
        Assert.Equal(ExpectedUserId, userId);
    }

    [Fact]
    public void UserId_ShouldThrowUnauthorized_WhenNameIdentifierClaimIsMissing()
    {
        // Arrange
        var controller = CreateController();

        // Act
        var exception = Record.Exception(() => controller.GetUserId());

        // Assert
        var problem = Assert.IsType<ApiProblemException>(exception);
        Assert.Equal(StatusCodes.Status401Unauthorized, problem.StatusCode);
        Assert.Equal(ApiErrorCodes.MissingUserIdentifier, problem.MessageKey);
    }

    [Fact]
    public void UserId_ShouldRejectSubjectClaim_WhenNameIdentifierClaimIsMissing()
    {
        // Arrange
        var controller = CreateController(new Claim("sub", ExpectedUserId));

        // Act
        var exception = Record.Exception(() => controller.GetUserId());

        // Assert
        Assert.IsType<ApiProblemException>(exception);
    }

    private static TestAuthenticatedController CreateController(params Claim[] claims) => new()
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims))
            }
        }
    };

    private sealed class TestAuthenticatedController : AuthenticatedController
    {
        public string GetUserId() => UserId;
    }
}