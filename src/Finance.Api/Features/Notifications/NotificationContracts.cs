using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using Finance.Api.Validators;

namespace Finance.Api.Features.Notifications;

public sealed record NotificationSettingsRequest(bool Email, bool Push, TimeOnly SendTime, string Language)
    : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Language is not ("en" or "pl") || SendTime.Ticks % TimeSpan.TicksPerMinute != 0)
            yield return InputLimits.Error("settings", "NotificationSettingsInvalid");
    }
}

public sealed record ReminderRule(int DaysBefore, bool CalendarMonth, bool Email, bool Push,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? MonthsBefore = null)
{
    internal const int MaximumDaysBefore = 31;
    internal const int MaximumMonthsBefore = 12;
    internal int CalendarMonthsBefore => MonthsBefore ?? (CalendarMonth ? 1 : 0);

    public DateOnly SendDate(DateOnly dueOn) =>
        CalendarMonthsBefore > 0 ? dueOn.AddMonths(-CalendarMonthsBefore) : dueOn.AddDays(-DaysBefore);

    internal static bool AreValid(ReminderRule[]? rules, int maxMonths) =>
        rules is not null && rules.Length <= MaximumDaysBefore + 1 + maxMonths &&
        rules.All(rule => rule is not null && (rule.Email || rule.Push) &&
            rule.DaysBefore is >= 0 and <= MaximumDaysBefore && rule.CalendarMonthsBefore <= maxMonths &&
            (rule.MonthsBefore is null || (!rule.CalendarMonth && rule.MonthsBefore > 0)) &&
            (rule.CalendarMonthsBefore == 0 || rule.DaysBefore == 0)) &&
        rules.Select(rule => (rule.DaysBefore, rule.CalendarMonthsBefore)).Distinct().Count() == rules.Length;

    internal static ReminderRule[] Deserialize(string json) => JsonSerializer.Deserialize<ReminderRule[]>(json) ?? [];
}

public sealed record BillReminderRequest(ReminderRule[] Rules) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!ReminderRule.AreValid(Rules, ReminderRule.MaximumMonthsBefore))
            yield return InputLimits.Error("rules", "NotificationRulesInvalid");
    }
}

public sealed record PersonalReminderRequest(string Name, DateOnly DueOn, ReminderRule[] Rules) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length > 100)
            yield return InputLimits.Error("name", "NotificationReminderInvalid");
        if (Rules is not { Length: > 0 } || !ReminderRule.AreValid(Rules, 1))
            yield return InputLimits.Error("rules", "NotificationRulesInvalid");
    }
}

public sealed record NotificationDeviceRequest(string Label, string Endpoint, string PublicKey, string Auth)
    : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Label) || Label.Trim().Length > 80 ||
            !NotificationPush.IsTrustedEndpoint(Endpoint) ||
            !NotificationPush.IsSubscriptionKey(PublicKey, 65) ||
            !NotificationPush.IsSubscriptionKey(Auth, 16))
            yield return InputLimits.Error("device", "NotificationDeviceInvalid");
    }
}

public sealed record BillReminderResponse(Guid Id, Guid WalletId, string WalletName, string Name, ReminderRule[] Rules);
public sealed record PersonalReminderResponse(Guid Id, string Name, DateOnly DueOn, ReminderRule[] Rules);
public sealed record NotificationDeviceResponse(Guid Id, string Label, DateTimeOffset RegisteredAt);
public sealed record NotificationPanelResponse(NotificationSettingsRequest Settings, string EmailAddress,
    string? PushPublicKey, IReadOnlyList<BillReminderResponse> Bills, IReadOnlyList<PersonalReminderResponse> Reminders,
    IReadOnlyList<NotificationDeviceResponse> Devices);
