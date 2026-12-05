using Finance.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.Notifications;

public sealed class ReminderDeliveryQueue(FinanceDbContext database)
{
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(60)];

    public async Task<HashSet<string>> UnavailableAsync(DateOnly today, DateTimeOffset now, CancellationToken token)
    {
        var ids = await database.NotificationDeliveries.AsNoTracking()
            .Where(item => item.SendOn == today && (item.Finished || item.RetryAfter > now ||
                item.Attempts >= RetryDelays.Length + 1)).Select(item => item.Id).ToListAsync(token);
        return ids.ToHashSet(StringComparer.Ordinal);
    }

    public Task<NotificationDelivery?> TryClaimAsync(string id, DateOnly sendOn, DateTimeOffset now, CancellationToken token)
        => database.RunNamedMutationAsync<NotificationDelivery?>(async () =>
        {
            var item = await database.NotificationDeliveries.SingleOrDefaultAsync(item => item.Id == id, token);
            if (item is { Finished: true } || item?.RetryAfter > now || item?.Attempts >= RetryDelays.Length + 1)
                return null;
            if (item is null)
            {
                item = new NotificationDelivery { Id = id, SendOn = sendOn };
                database.NotificationDeliveries.Add(item);
            }
            item.Version = Guid.NewGuid();
            item.Attempts++;
            item.RetryAfter = now.AddMinutes(2);
            try { await database.SaveChangesAsync(token); }
            catch (DbUpdateConcurrencyException) { return null; }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 }) { return null; }
            return item;
        }, token);

    public async Task CompleteAsync(NotificationDelivery item, DeliveryResult result, DateTimeOffset now,
        CancellationToken token)
    {
        item.Version = Guid.NewGuid();
        if (result == DeliveryResult.Changed)
        {
            item.Attempts--;
            item.RetryAfter = now;
        }
        else if (result == DeliveryResult.Retry && item.Attempts <= RetryDelays.Length)
            item.RetryAfter = now.Add(RetryDelays[item.Attempts - 1]);
        else
            item.Finished = true;
        try { await database.SaveChangesAsync(token); }
        catch (DbUpdateConcurrencyException) { /* Another worker acquired the expired lease. */ }
    }

    public Task DeleteOldAsync(DateOnly before, CancellationToken token)
        => database.NotificationDeliveries.Where(item => item.SendOn < before).ExecuteDeleteAsync(token);
}

public enum DeliveryResult { Finished, Retry, Changed }
