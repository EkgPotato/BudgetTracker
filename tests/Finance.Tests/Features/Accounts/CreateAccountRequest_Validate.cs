using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using Finance.Api.Features.Accounts;
using Finance.Domain.Enums;
using Xunit;

namespace Finance.Tests.Features.Accounts;

public sealed class CreateAccountRequest_Validate
{
    [Theory]
    [InlineData("0")]
    [InlineData("0.01")]
    [InlineData("999999999999999.99")]
    public void Validate_ShouldAcceptAmount_WhenAmountIsWithinLimits(string value)
    {
        // Arrange
        var amount = decimal.Parse(value, CultureInfo.InvariantCulture);
        var request = new CreateAccountRequest(
            BudgetSpaceId: Guid.NewGuid(),
            Name: new string('a', 100),
            Type: AccountType.Savings,
            OpeningBalance: amount,
            OpeningBalanceDate: null,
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
    public void Validate_ShouldAcceptMissingOpeningBalance_WhenOtherFieldsAreValid()
    {
        // Arrange
        var request = new CreateAccountRequest(
            BudgetSpaceId: Guid.NewGuid(),
            Name: "Account",
            Type: AccountType.Bank,
            OpeningBalance: null,
            OpeningBalanceDate: null);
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
    public void Validate_ShouldReportEachField_WhenSeveralFieldsAreInvalid()
    {
        // Arrange
        var request = new CreateAccountRequest(
            BudgetSpaceId: Guid.NewGuid(),
            Name: new string('a', 101),
            Type: AccountType.Cash,
            OpeningBalance: -1m,
            OpeningBalanceDate: null,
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
        Assert.Equal(new[] { "Description", "Name", "OpeningBalance", "Type" },
            results.SelectMany(result => result.MemberNames).OrderBy(name => name, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldReportName_WhenNameIsMissing(string? name)
    {
        // Arrange
        var request = new CreateAccountRequest(
            BudgetSpaceId: Guid.NewGuid(),
            Name: name,
            Type: AccountType.Bank,
            OpeningBalance: null,
            OpeningBalanceDate: null);
        var results = new List<ValidationResult>();

        // Act
        var valid = Validator.TryValidateObject(
            instance: request,
            validationContext: new ValidationContext(request),
            validationResults: results,
            validateAllProperties: true);

        // Assert
        Assert.False(valid);
        Assert.Equal(nameof(CreateAccountRequest.Name), Assert.Single(Assert.Single(results).MemberNames));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("0.001")]
    [InlineData("1000000000000000")]
    public void Validate_ShouldReportOpeningBalance_WhenAmountIsInvalid(string value)
    {
        // Arrange
        var amount = decimal.Parse(value, CultureInfo.InvariantCulture);
        var request = new CreateAccountRequest(
            BudgetSpaceId: Guid.NewGuid(),
            Name: "Account",
            Type: AccountType.Bank,
            OpeningBalance: amount,
            OpeningBalanceDate: null);
        var results = new List<ValidationResult>();

        // Act
        var valid = Validator.TryValidateObject(
            instance: request,
            validationContext: new ValidationContext(request),
            validationResults: results,
            validateAllProperties: true);

        // Assert
        Assert.False(valid);
        Assert.Equal(nameof(CreateAccountRequest.OpeningBalance), Assert.Single(Assert.Single(results).MemberNames));
    }
}