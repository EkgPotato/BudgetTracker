using Finance.Domain.Entities;
using Finance.Domain.Enums;

namespace Finance.Api.Features.BudgetPlanning;

internal static class BillSchedule
{
    internal static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public static DateOnly Today(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), Warsaw).DateTime);

    public static IEnumerable<(RecurringBillRevision Revision, DateOnly DueOn, Guid Version)> PendingDates(
        IReadOnlyList<RecurringBillRevision> revisions, IReadOnlyList<RecurringBillOccurrence> occurrences,
        DateOnly from, DateOnly through)
    {
        var decisions = occurrences.ToDictionary(item => (item.BillId, item.DueOn));
        foreach (var revision in revisions)
        {
            foreach (var date in DueDates(revision, from, through))
            {
                if (!decisions.ContainsKey((revision.BillId, date)))
                    yield return (revision, date, revision.Id);
            }
        }

        // A reopened payment keeps its original revision even if the schedule changed before its due date.
        var revisionsById = revisions.ToDictionary(item => item.Id);
        foreach (var decision in occurrences)
        {
            if (decision is { Status: BillOccurrenceStatus.Pending } && decision.DueOn >= from &&
                decision.DueOn <= through && revisionsById.TryGetValue(decision.RevisionId, out var revision))
                yield return (revision, decision.DueOn, decision.Version);
        }
    }

    public static IEnumerable<DateOnly> DueDates(RecurringBillRevision revision, DateOnly from, DateOnly through)
    {
        var firstDueOn = revision.FirstDueOn;
        if (from < revision.EffectiveFrom) from = revision.EffectiveFrom;
        if (from < firstDueOn) from = firstDueOn;
        if (revision.EffectiveUntil is DateOnly until && through >= until) through = until.AddDays(-1);
        if (from > through) yield break;

        var firstPeriod = PeriodIndex(firstDueOn, from, revision.Frequency);
        var lastPeriod = PeriodIndex(firstDueOn, through, revision.Frequency);
        for (var period = firstPeriod; period <= lastPeriod; period++)
        {
            // Always count from the original anchor so February does not move a March 31 deadline.
            var dueOn = revision.Frequency switch
            {
                BillFrequency.Weekly => firstDueOn.AddDays(period * 7),
                BillFrequency.Monthly => firstDueOn.AddMonths(period),
                BillFrequency.Yearly => firstDueOn.AddYears(period),
                _ => throw new InvalidOperationException("Unknown bill frequency.")
            };
            if (dueOn >= from && dueOn <= through) yield return dueOn;
        }
    }

    private static int PeriodIndex(DateOnly anchor, DateOnly date, BillFrequency frequency) => frequency switch
    {
        BillFrequency.Weekly => (date.DayNumber - anchor.DayNumber) / 7,
        BillFrequency.Monthly => (date.Year - anchor.Year) * 12 + date.Month - anchor.Month,
        BillFrequency.Yearly => date.Year - anchor.Year,
        _ => throw new InvalidOperationException("Unknown bill frequency.")
    };
}
