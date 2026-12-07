using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Finance.Api.Features.Accounts;
using Finance.Domain.Enums;
using Xunit;

namespace Finance.Tests.Features.Accounts;

public sealed class UpdateAccountRequest_Validate
{
    [Fact]
    public void Validate_ShouldAcceptSharedFields_WhenFieldsAreValid()
    {
        // Arrange
        var request = new UpdateAccountRequest(
            BudgetSpaceId: Guid.NewGuid(),
            Name: new string('a', 100),
            Type: AccountType.Savings,
            Description: new string('b', 500));
        var results = new List<ValidationResult>();

        // Act
        var valid = Validator.TryValidateObject(
            instance: request,
            validationContext: new ValidationContext(request),
            validationResults: results,
            validateAllProperties: true);

        // Assert
        Assert.True(valid);
        Assert.Empty(results);
    }

    [Fact]
    public void Validate_ShouldReportEachField_WhenSharedFieldsAreInvalid()
    {
        // Arrange
        var request = new UpdateAccountRequest(
            BudgetSpaceId: Guid.NewGuid(),
            Name: new string('a', 101),
            Type: AccountType.Cash,
            Description: new string('b', 501));
        var results = new List<ValidationResult>();

        // Act
        var valid = Validator.TryValidateObject(
            instance: request,
            validationContext: new ValidationContext(request),
            validationResults: results,
            validateAllProperties: true);

        // Assert
        Assert.False(valid);
        Assert.Equal(["Description", "Name", "Type"],
            results.SelectMany(result => result.MemberNames).OrderBy(name => name, StringComparer.Ordinal));
    }
}