using System;
using Finance.Api.Errors;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Finance.Tests.Errors;

public sealed class ApiProblemException_Constructor
{
    [Fact]
    public void Constructor_ShouldPreserveErrorDetails_WhenInnerExceptionIsProvided()
    {
        // Arrange
        var innerException = new InvalidOperationException();
        const int statusCode = StatusCodes.Status409Conflict;
        const string messageKey = "AccountNameAlreadyExists";

        // Act
        var exception = new ApiProblemException(statusCode, messageKey, innerException);

        // Assert
        Assert.Equal(statusCode, exception.StatusCode);
        Assert.Equal(messageKey, exception.MessageKey);
        Assert.Equal(messageKey, exception.Message);
        Assert.Same(innerException, exception.InnerException);
    }

    [Fact]
    public void Constructor_ShouldSetInnerExceptionToNull_WhenInnerExceptionIsNotProvided()
    {
        // Arrange
        const int statusCode = StatusCodes.Status401Unauthorized;
        const string messageKey = "MissingUserIdentifier";

        // Act
        var exception = new ApiProblemException(statusCode, messageKey);

        // Assert
        Assert.Null(exception.InnerException);
    }
}