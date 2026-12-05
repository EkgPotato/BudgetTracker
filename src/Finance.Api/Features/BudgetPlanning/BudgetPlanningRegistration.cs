namespace Finance.Api.Features.BudgetPlanning;

internal static class BudgetPlanningRegistration
{
    public static void AddBudgetPlanning(this IServiceCollection services)
    {
        services.AddScoped<CategoryLimitsService>();
        services.AddScoped<RecurringBillsService>();
    }
}
