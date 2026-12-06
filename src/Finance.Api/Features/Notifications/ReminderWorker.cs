using Finance.Api.Configuration.Smtp;
using Finance.Api.Features.BudgetPlanning;
using Finance.Api.Services;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features.Notifications;

public sealed class ReminderWorker(IServiceScopeFactory scopes, TimeProvider time, ILogger<ReminderWorker> logger)
    : BackgroundService
{
    private DateOnly? lastCleanup;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        do
        {
            try { await ProcessAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError("Reminder processing failed ({ErrorType}).", ex.GetType().Name); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessAsync(CancellationToken token)
    {
        var today = BillSchedule.Today(time);
        var now = time.GetUtcNow();
        await using var scan = scopes.CreateAsyncScope();
        var queue = scan.ServiceProvider.GetRequiredService<ReminderDeliveryQueue>();
        if (lastCleanup != today)
        {
            await queue.DeleteOldAsync(today.AddDays(-45), token);
            lastCleanup = today;
        }
        var targets = await scan.ServiceProvider.GetRequiredService<ReminderSchedule>().DueAsync(today, now, token);
        if (targets.Count == 0) return;
        var unavailable = await queue.UnavailableAsync(today, now, token);
        foreach (var target in targets)
        {
            if (BillSchedule.Today(time) != today) break;
            if (!unavailable.Add(target.DeliveryId)) continue;
            try { await ProcessTargetAsync(target, token); }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                logger.LogError("A reminder queue entry could not be processed ({ErrorType}).", ex.GetType().Name);
            }
        }
    }

    private async Task ProcessTargetAsync(ReminderTarget target, CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var queue = services.GetRequiredService<ReminderDeliveryQueue>();
        var now = time.GetUtcNow();
        var delivery = await queue.TryClaimAsync(target.DeliveryId, target.SendOn, now, token);
        if (delivery is null) return;

        var result = DeliveryResult.Changed;
        if (BillSchedule.Today(time) == target.SendOn)
        {
            var schedule = services.GetRequiredService<ReminderSchedule>();
            var candidates = await schedule.DueAsync(target.SendOn, time.GetUtcNow(), token, target);
            var current = candidates.SingleOrDefault(item => item.DeliveryId == target.DeliveryId);
            if (current is not null && BillSchedule.Today(time) == target.SendOn)
                result = await SendAsync(current, services, token);
        }
        await queue.CompleteAsync(delivery, result, time.GetUtcNow(), token);
    }

    private async Task<DeliveryResult> SendAsync(ReminderTarget target, IServiceProvider services, CancellationToken token)
    {
        var channel = target.Device is null ? "email" : "push";
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(45));
        try
        {
            if (target.Device is { } device)
            {
                var midnight = ReminderSchedule.ScheduledAt(target.SendOn.AddDays(1), TimeOnly.MinValue);
                var ttl = Math.Clamp((int)(midnight - time.GetUtcNow()).TotalSeconds, 0, 12 * 60 * 60);
                var outcome = await services.GetRequiredService<NotificationPush>()
                    .SendAsync(device, target.Language, target.DeliveryId, ttl, deadline.Token);
                if (outcome == PushResult.Expired)
                {
                    var database = services.GetRequiredService<FinanceDbContext>();
                    await database.NotificationDevices.Where(item => item.Id == device.Id &&
                        item.UserId == device.UserId && item.RegisteredAt == device.RegisteredAt).ExecuteDeleteAsync(token);
                }
                else if (outcome == PushResult.Rejected)
                    logger.LogWarning("A push provider rejected reminder delivery.");
            }
            else
            {
                var mail = services.GetRequiredService<IOptions<SmtpOptions>>().Value;
                var link = mail.FrontendUrl.TrimEnd('/') + "/notifications";
                await services.GetRequiredService<IEmailSender>().SendReminderAsync(target.Email!, target.Source.Name,
                    target.Source.DueOn, target.Language, link, deadline.Token);
            }
            return DeliveryResult.Finished;
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            logger.LogWarning("Reminder delivery via {Channel} failed ({ErrorType}).", channel, ex.GetType().Name);
            return DeliveryResult.Retry;
        }
    }
}
