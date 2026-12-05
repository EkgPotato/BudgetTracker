using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Finance.Api.Errors;
using Finance.Api.Features.BudgetPlanning;
using Finance.Api.Features.BudgetSpaces;
using Finance.Domain.Entities;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features.Notifications;

public sealed class NotificationsService(FinanceDbContext database, TimeProvider time, IOptions<NotificationPushOptions> push)
{
    public async Task<NotificationPanelResponse> GetAsync(string userId, CancellationToken token)
    {
        var settings = await database.NotificationPreferences.AsNoTracking().SingleOrDefaultAsync(item => item.UserId == userId, token);
        var email = await database.Users.Where(item => item.Id == userId && item.EmailConfirmed)
            .Select(item => item.Email).SingleOrDefaultAsync(token);
        var bills = await (from item in ReadableBills(userId).AsNoTracking()
                           join space in database.BudgetSpaces on item.Bill!.BudgetSpaceId equals space.Id
                           orderby space.Name, item.Name
                           select new { item.BillId, BudgetSpaceId = space.Id, WalletName = space.Name, item.Name })
            .ToListAsync(token);
        var rules = await database.BillNotificationRules.AsNoTracking().Where(item => item.UserId == userId)
            .ToDictionaryAsync(item => item.BillId, item => item.RulesJson, token);
        var reminders = await database.PersonalReminders.AsNoTracking().Where(item => item.UserId == userId)
            .OrderBy(item => item.DueOn).ThenBy(item => item.Name).ToListAsync(token);
        var devices = await database.NotificationDevices.AsNoTracking().Where(item => item.UserId == userId)
            .OrderByDescending(item => item.RegisteredAt)
            .Select(item => new NotificationDeviceResponse(item.Id, item.Label, item.RegisteredAt)).ToListAsync(token);

        return new NotificationPanelResponse(settings is null
                ? new(false, false, new TimeOnly(9, 0), CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
                : new(settings.Email, settings.Push, settings.SendTime, settings.Language),
            email ?? string.Empty, push.Value.IsConfigured ? push.Value.PublicKey : null,
            bills.Select(item => new BillReminderResponse(item.BillId, item.BudgetSpaceId, item.WalletName, item.Name,
                rules.TryGetValue(item.BillId, out var saved) ? ReminderRule.Deserialize(saved) : [])).ToList(),
            reminders.Select(ToResponse).ToList(), devices);
    }

    public async Task SetSettingsAsync(string userId, NotificationSettingsRequest request, CancellationToken token)
    {
        var item = await database.NotificationPreferences.SingleOrDefaultAsync(item => item.UserId == userId, token);
        if (item is null)
        {
            item = new NotificationPreference { UserId = userId };
            database.NotificationPreferences.Add(item);
        }
        item.Email = request.Email;
        item.Push = request.Push;
        item.SendTime = request.SendTime;
        item.Language = request.Language;
        await SaveAsync(token);
    }

    public Task SetBillAsync(string userId, Guid billId, BillReminderRequest request, CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
        {
            if (!await ReadableBills(userId).AnyAsync(item => item.BillId == billId, token)) throw NotFound();
            var item = await database.BillNotificationRules.SingleOrDefaultAsync(
                item => item.BillId == billId && item.UserId == userId, token);
            if (request.Rules.Length == 0)
            {
                if (item is not null) database.BillNotificationRules.Remove(item);
            }
            else
            {
                if (item is null)
                {
                    item = new BillNotificationRule { BillId = billId, UserId = userId };
                    database.BillNotificationRules.Add(item);
                }
                item.RulesJson = JsonSerializer.Serialize(request.Rules);
            }
            await SaveAsync(token);
            return true;
        }, token);

    public async Task<PersonalReminderResponse> SavePersonalAsync(string userId, Guid? id, PersonalReminderRequest request,
        CancellationToken token)
    {
        if (request.DueOn < BillSchedule.Today(time))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "NotificationDateInvalid");
        var item = id is Guid key ? await FindPersonalAsync(userId, key, token) : new PersonalReminder { UserId = userId };
        if (id is null) database.PersonalReminders.Add(item);
        item.Name = request.Name.Trim();
        item.DueOn = request.DueOn;
        item.RulesJson = JsonSerializer.Serialize(request.Rules);
        await SaveAsync(token);
        return ToResponse(item);
    }

    public async Task DeletePersonalAsync(string userId, Guid id, CancellationToken token)
    {
        database.PersonalReminders.Remove(await FindPersonalAsync(userId, id, token));
        await SaveAsync(token);
    }

    public async Task<NotificationDeviceResponse> SaveDeviceAsync(string userId, NotificationDeviceRequest request,
        CancellationToken token)
    {
        if (!push.Value.IsConfigured)
            throw new ApiProblemException(StatusCodes.Status503ServiceUnavailable, "NotificationPushUnavailable");
        var endpointHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.Endpoint)));
        var item = await database.NotificationDevices.SingleOrDefaultAsync(item => item.EndpointHash == endpointHash, token);
        if (item is null)
        {
            item = new NotificationDevice { EndpointHash = endpointHash };
            database.NotificationDevices.Add(item);
        }
        item.UserId = userId;
        item.Label = request.Label.Trim();
        item.Endpoint = request.Endpoint;
        item.PublicKey = request.PublicKey;
        item.Auth = request.Auth;
        item.RegisteredAt = time.GetUtcNow();
        await SaveAsync(token);
        return new NotificationDeviceResponse(item.Id, item.Label, item.RegisteredAt);
    }

    public async Task DeleteDeviceAsync(string userId, Guid id, CancellationToken token)
    {
        var item = await database.NotificationDevices.SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, token);
        if (item is null) throw NotFound();
        database.NotificationDevices.Remove(item);
        await SaveAsync(token);
    }

    private IQueryable<RecurringBillRevision> ReadableBills(string userId)
    {
        var spaces = database.AccessibleSpaces(userId);
        return database.RecurringBillRevisions.Where(item => item.EffectiveUntil == null && !item.Bill!.IsEnded &&
            spaces.Contains(item.Bill.BudgetSpaceId));
    }

    private async Task<PersonalReminder> FindPersonalAsync(string userId, Guid id, CancellationToken token)
        => await database.PersonalReminders.SingleOrDefaultAsync(item => item.UserId == userId && item.Id == id, token)
            ?? throw NotFound();

    private static PersonalReminderResponse ToResponse(PersonalReminder item)
        => new(item.Id, item.Name, item.DueOn, ReminderRule.Deserialize(item.RulesJson));

    private async Task SaveAsync(CancellationToken token)
    {
        try { await database.SaveNamedMutationAsync("NotificationConflict", token); }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ApiProblemException(StatusCodes.Status409Conflict, "NotificationConflict", exception);
        }
    }

    private static ApiProblemException NotFound()
        => new(StatusCodes.Status404NotFound, "NotificationNotFound");
}
