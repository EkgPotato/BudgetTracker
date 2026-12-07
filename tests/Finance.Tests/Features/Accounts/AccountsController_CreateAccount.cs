using System;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Finance.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Finance.Tests.Features.Accounts;

public sealed class AccountsController_CreateAccount(ApiContractTests.TestApiFactory factory)
    : IClassFixture<ApiContractTests.TestApiFactory>
{
    [Fact]
    public async Task CreateAccount_ShouldReturnFieldErrors_WhenMultipleFieldsAreInvalid()
    {
        // Arrange
        const string password = "IntegrationPass123!";
        var email = $"account-validation-{Guid.NewGuid():N}@example.test";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
            var result = await users.CreateAsync(new FinanceUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            }, password);
            
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(string.Join(", ", result.Errors));
            }
        }

        using var client = factory.CreateCookieClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        login.EnsureSuccessStatusCode();
        var request = new
        {
            budgetSpaceId = Guid.NewGuid(),
            name = " ",
            type = "cash",
            openingBalance = -1m,
            description = new string('x', 501)
        };

        // Act
        using var response = await client.PostAsJsonAsync("/api/accounts", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var errors = body.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Name", out _));
        Assert.True(errors.TryGetProperty("Type", out _));
        Assert.True(errors.TryGetProperty("OpeningBalance", out _));
        Assert.True(errors.TryGetProperty("Description", out _));
    }
}