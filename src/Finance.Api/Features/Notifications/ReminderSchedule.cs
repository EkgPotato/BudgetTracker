using System.Security.Cryptography;
using System.Text;
using Finance.Api.Features.BudgetPlanning;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features.Notifications;

public sealed class ReminderSchedule(FinanceDbContext database, IOptions<NotificationPushOptions> push)
{
    public async Task<IReadOnlyList<ReminderTarget>> DueAsync(DateOnly today, DateTimeOffset now, CancellationToken token,
        ReminderTarget? match = null)
    {
        var matchingUserId = match?.Source.UserId;
        var users = await (from preference in database.NotificationPreferences.AsNoTracking()
                           join user in database.Users.AsNoTracking() on preference.UserId equals user.Id
                           where user.EmailConfirmed && (preference.Email || preference.Push) &&
                                 (matchingUserId == null || preference.UserId == matchingUserId)
                           select new { Preference = preference, user.Email }).ToListAsync(token);
        var ready = users.Where(item => ScheduledAt(today, item.Preference.SendTime) <= now)
            .ToDictionary(item => item.Preference.UserId);
        if (ready.Count == 0) return [];

        var userIds = ready.Keys.ToArray();
        var sources = await SourcesAsync(today, userIds, match, token);
        if (sources.Count == 0) return [];

        var devices = await DevicesAsync(ready.Values.Where(item => item.Preference.Push)
            .Select(item => item.Preference.UserId).ToArray(), match, token);
        var result = new List<ReminderTarget>();
        foreach (var source in sources)
        {
            var user = ready[source.UserId];
            var rulesToday = source.Rules.Where(rule => rule.SendDate(source.DueOn) == today)
                .ToArray();
            if (user.Preference.Email && !string.IsNullOrEmpty(user.Email) && rulesToday.Any(rule => rule.Email))
                result.Add(new ReminderTarget(source, user.Preference.Language, user.Email, null, today));
            if (rulesToday.Any(rule => rule.Push))
                result.AddRange(devices[source.UserId].Select(device =>
                    new ReminderTarget(source, user.Preference.Language, null, device, today)));
        }
        return result;
    }

    internal static DateTimeOffset ScheduledAt(DateOnly day, TimeOnly time)
    {
        var local = day.ToDateTime(time);
        var zone = BillSchedule.Warsaw;
        // On the spring transition use the first valid minute. During the autumn overlap use the first occurrence.
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    private async Task<ILookup<string, NotificationDevice>> DevicesAsync(string[] userIds, ReminderTarget? match,
        CancellationToken token)
    {
        if (!push.Value.IsConfigured || userIds.Length == 0 || match is { Device: null })
            return Array.Empty<NotificationDevice>().ToLookup(item => item.UserId);

        var query = database.NotificationDevices.AsNoTracking().Where(item => userIds.Contains(item.UserId));
        if (match?.Device is { } device) query = query.Where(item => item.Id == device.Id);
        return (await query.ToListAsync(token)).ToLookup(item => item.UserId);
    }

    private async Task<List<ReminderSource>> SourcesAsync(DateOnly today, string[] userIds, ReminderTarget? match,
        CancellationToken token)
    {
        var through = today.AddDays(ReminderRule.MaximumDaysBefore);
        var sources = new List<ReminderSource>();
        if (match?.Source.IsBill != true)
        {
            var personal = database.PersonalReminders.AsNoTracking().Where(item => userIds.Contains(item.UserId) &&
                item.DueOn >= today && item.DueOn <= through);
            if (match is not null) personal = personal.Where(item => item.Id == match.Source.Id);
            sources.AddRange((await personal.ToListAsync(token)).Select(item =>
                new ReminderSource(item.UserId, item.Id, false, item.Name, item.DueOn, ReminderRule.Deserialize(item.RulesJson))));
        }
        if (match?.Source.IsBill == false) return sources;

        var billRules = from rule in database.BillNotificationRules.AsNoTracking()
                        join bill in database.RecurringBills on rule.BillId equals bill.Id
                        where userIds.Contains(rule.UserId) &&
                            database.BudgetSpaceMembers.Any(member => member.BudgetSpaceId == bill.BudgetSpaceId &&
                                member.UserId == rule.UserId && member.BudgetSpace!.IsActive &&
                                (member.Role == BudgetSpaceRole.Owner || member.Role == BudgetSpaceRole.Editor))
                        select rule;
        if (match is not null) billRules = billRules.Where(item => item.BillId == match.Source.Id);
        var rulesByBill = (await billRules.ToListAsync(token))
            .Select(rule => new { rule.UserId, rule.BillId, Rules = ReminderRule.Deserialize(rule.RulesJson) })
            .ToLookup(item => item.BillId);
        if (rulesByBill.Count == 0) return sources;

        var months = rulesByBill.SelectMany(bill => bill).SelectMany(item => item.Rules)
            .Select(rule => rule.CalendarMonthsBefore).DefaultIfEmpty().Max();
        if (months > 0)
        {
            var lastCandidate = today.AddMonths(months);
            // All later days in the target month can map back to today's shorter month end.
            if (today.Day == DateTime.DaysInMonth(today.Year, today.Month))
                lastCandidate = new DateOnly(lastCandidate.Year, lastCandidate.Month,
                    DateTime.DaysInMonth(lastCandidate.Year, lastCandidate.Month));
            if (lastCandidate > through) through = lastCandidate;
        }

        var billIds = rulesByBill.Select(item => item.Key).ToArray();
        var revisions = await database.RecurringBillRevisions.AsNoTracking()
            .Where(item => billIds.Contains(item.BillId) && item.EffectiveFrom <= through).ToListAsync(token);
        var decisions = await database.RecurringBillOccurrences.AsNoTracking()
            .Where(item => billIds.Contains(item.BillId) && item.DueOn >= today && item.DueOn <= through).ToListAsync(token);
        foreach (var (revision, date, _) in BillSchedule.PendingDates(revisions, decisions, today, through))
            sources.AddRange(rulesByBill[revision.BillId].Select(rule =>
                new ReminderSource(rule.UserId, revision.BillId, true, revision.Name, date, rule.Rules)));
        return sources;
    }
}

public sealed record ReminderSource(string UserId, Guid Id, bool IsBill, string Name, DateOnly DueOn, ReminderRule[] Rules);

public sealed record ReminderTarget(ReminderSource Source, string Language, string? Email, NotificationDevice? Device,
    DateOnly SendOn)
{
    public string DeliveryId => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(FormattableString.Invariant(
        $"{Source.UserId}|{Source.IsBill}|{Source.Id}|{Source.DueOn:yyyy-MM-dd}|{SendOn:yyyy-MM-dd}|{Device?.Id}"))));
}
