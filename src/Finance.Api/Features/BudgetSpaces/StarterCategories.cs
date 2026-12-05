using System.Globalization;
using Finance.Domain.Entities;
using Finance.Domain.Enums;

namespace Finance.Api.Features.BudgetSpaces;

internal static class StarterCategories
{
    public static void AddTo(BudgetSpace space)
    {
        var polish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl";
        Add(polish ? "Zakupy spożywcze" : "Groceries", TransactionKind.Expense, 10);
        Add(polish ? "Dom" : "Home", TransactionKind.Expense, 20);
        Add("Transport", TransactionKind.Expense, 30);
        Add(polish ? "Rozrywka" : "Entertainment", TransactionKind.Expense, 40);
        Add(polish ? "Wynagrodzenie" : "Salary", TransactionKind.Income, 10);

        void Add(string name, TransactionKind kind, int sortOrder) => space.Categories.Add(new Category
        {
            BudgetSpaceId = space.Id,
            Name = name,
            AppliesTo = kind,
            SortOrder = sortOrder
        });
    }
}
