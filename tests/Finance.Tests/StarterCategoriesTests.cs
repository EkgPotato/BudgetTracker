using System;
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Finance.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Finance.Tests;

public sealed class StarterCategoriesTests(ApiContractTests.TestApiFactory factory)
    : IClassFixture<ApiContractTests.TestApiFactory>
{
    [Theory]
    [InlineData("pl", "Zakupy spożywcze", "Wynagrodzenie")]
    [InlineData("en", "Groceries", "Salary")]
    public async Task Both_wallet_creation_paths_add_localized_expense_and_income_categories(
        string culture, string groceries, string salary)
    {
        const string password = "StarterCategoriesOnly123!";
        var email = $"starter-{Guid.NewGuid():N}@example.test";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
            Assert.True((await users.CreateAsync(new FinanceUser
            {
                UserName = email, Email = email, EmailConfirmed = true
            }, password)).Succeeded);
        }

        using var client = factory.CreateCookieClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var onboarding = await client.PostAsJsonAsync("/api/auth/onboarding", new
        {
            displayName = "Example", budgetSpaceName = "First wallet", accountName = "Main account",
            accountType = "bank", openingBalance = 0
        });
        Assert.Equal(HttpStatusCode.OK, onboarding.StatusCode);
        using var secondWallet = await client.PostAsJsonAsync("/api/budget-spaces", new { name = "Second wallet" });
        Assert.Equal(HttpStatusCode.Created, secondWallet.StatusCode);

        var wallets = await client.GetFromJsonAsync<JsonElement[]>("/api/budget-spaces");
        Assert.NotNull(wallets);
        Assert.Equal(2, wallets.Length);
        foreach (var wallet in wallets)
        {
            var categories = await client.GetFromJsonAsync<JsonElement[]>($"/api/categories?budgetSpaceId={wallet.GetProperty("id")}");
            Assert.NotNull(categories);
            Assert.Equal(4, categories.Count(category => category.GetProperty("appliesTo").GetString() == "expense"));
            Assert.Contains(categories, category => category.GetProperty("name").GetString() == groceries);
            var income = Assert.Single(categories, category => category.GetProperty("appliesTo").GetString() == "income");
            Assert.Equal(salary, income.GetProperty("name").GetString());
        }
    }
}
