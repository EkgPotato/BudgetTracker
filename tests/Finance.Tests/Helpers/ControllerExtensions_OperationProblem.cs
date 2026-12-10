using System;
using Finance.Api.Errors;
using Finance.Api.Helpers;
using Finance.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Finance.Tests.Helpers;

public sealed class ControllerExtensions_OperationProblem
{
    [Theory]
    [InlineData("Name", "Name")]
    [InlineData(null, "")]
    public void OperationProblem_ShouldGroupMessagesInOrder_WhenErrorsShareTheSameKey(
        string? field,
        string expectedKey)
    {
        // Arrange
        using var controller = new TestController();
        var validation = ValidationResult.FromErrors(
            statusCode: StatusCodes.Status400BadRequest,
            errors: [("AccountNameRequired", field), (ApiErrorCodes.AccountNameAlreadyExists, field)]);
        string[] expectedMessages =
        [
            ValidationMessages.Get("AccountNameRequired"),
            ValidationMessages.Get(ApiErrorCodes.AccountNameAlreadyExists)
        ];

        // Act
        var result = controller.OperationProblem(validation);

        // Assert
        var problem = AssertValidationProblem(result, StatusCodes.Status400BadRequest);
        var group = Assert.Single(problem.Errors);
        Assert.Equal(expectedKey, group.Key);
        Assert.Equal(expectedMessages, group.Value);
    }

    [Fact]
    public void OperationProblem_ShouldReturnLocalizedMessagesByField_WhenDifferentFieldsAreInvalid()
    {
        // Arrange
        using var controller = new TestController();
        var validation = ValidationResult.FromErrors(
            statusCode: StatusCodes.Status400BadRequest,
            errors: [("AccountNameRequired", "Name"), ("AccountTypeInvalid", "Type")]);

        // Act
        var result = controller.OperationProblem(validation);

        // Assert
        var problem = AssertValidationProblem(result, StatusCodes.Status400BadRequest);
        Assert.Equal(2, problem.Errors.Count);
        Assert.Equal(ValidationMessages.Get("AccountNameRequired"), Assert.Single(problem.Errors["Name"]));
        Assert.Equal(ValidationMessages.Get("AccountTypeInvalid"), Assert.Single(problem.Errors["Type"]));
    }

    [Theory]
    [InlineData(StatusCodes.Status400BadRequest, "AccountNameRequired", "Name")]
    [InlineData(StatusCodes.Status404NotFound, ApiErrorCodes.AccountNotFound, null)]
    [InlineData(StatusCodes.Status409Conflict, ApiErrorCodes.AccountNameAlreadyExists, null)]
    public void OperationProblem_ShouldReturnLocalizedProblem_WhenThereIsOneError(
        int statusCode,
        string error,
        string? field)
    {
        // Arrange
        using var controller = new TestController();
        var validation = ValidationResult.FromErrors(
            statusCode: statusCode,
            errors: [(error, field)]);

        // Act
        var result = controller.OperationProblem(validation);

        // Assert
        var response = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(statusCode, response.StatusCode);
        var problem = Assert.IsType<ProblemDetails>(response.Value);
        Assert.Equal(statusCode, problem.Status);
        Assert.Equal(ValidationMessages.Get(error), problem.Detail);
        Assert.Equal(error, problem.Extensions["code"]);
    }

    [Fact]
    public void OperationProblem_ShouldThrowArgumentOutOfRangeException_WhenValidationSucceeds()
    {
        // Arrange
        using var controller = new TestController();
        var validation = ValidationResult.Success;

        // Act
        var exception = Record.Exception(() => controller.OperationProblem(validation));

        // Assert
        Assert.IsType<ArgumentOutOfRangeException>(exception);
    }

    [Fact]
    public void OperationProblem_ShouldUseEmptyKeyForGeneralErrors_WhenFieldAndGeneralErrorsAreCombined()
    {
        // Arrange
        using var controller = new TestController();
        var validation = ValidationResult.FromErrors(
            statusCode: StatusCodes.Status422UnprocessableEntity,
            errors: [("AccountNameRequired", "Name"), (ApiErrorCodes.BudgetSharingNotFound, null)]);

        // Act
        var result = controller.OperationProblem(validation);

        // Assert
        var problem = AssertValidationProblem(result, StatusCodes.Status422UnprocessableEntity);
        Assert.Equal(2, problem.Errors.Count);
        Assert.Equal(ValidationMessages.Get("AccountNameRequired"), Assert.Single(problem.Errors["Name"]));
        var generalError = Assert.Single(problem.Errors[string.Empty]);
        Assert.Equal(ValidationMessages.Get(ApiErrorCodes.BudgetSharingNotFound), generalError);
    }

    private static ValidationProblemDetails AssertValidationProblem(ActionResult result, int expectedStatusCode)
    {
        var response = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(expectedStatusCode, response.StatusCode);
        var problem = Assert.IsType<ValidationProblemDetails>(response.Value);
        Assert.Equal(expectedStatusCode, problem.Status);
        Assert.DoesNotContain("code", problem.Extensions.Keys);
        return problem;
    }

    private sealed class TestController : ControllerBase, IDisposable
    {
        private readonly ServiceProvider _provider;

        public TestController()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddControllers();
            _provider = services.BuildServiceProvider();
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = _provider }
            };
        }

        public void Dispose() => _provider.Dispose();
    }
}