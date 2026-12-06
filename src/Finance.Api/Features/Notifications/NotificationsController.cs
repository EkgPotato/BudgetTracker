using Finance.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.Notifications;

[Route(AuthenticatedRoutes.Notifications)]
public sealed class NotificationsController(NotificationsService notifications) : AuthenticatedController
{
    [HttpGet]
    public Task<NotificationPanelResponse> Get(CancellationToken token) => notifications.GetAsync(UserId, token);

    [HttpPut("settings")]
    public async Task<IActionResult> SetSettings(NotificationSettingsRequest request, CancellationToken token)
    {
        await notifications.SetSettingsAsync(UserId, request, token);
        return NoContent();
    }

    [HttpPut("bills/{id:guid}")]
    public async Task<IActionResult> SetBill(Guid id, BillReminderRequest request, CancellationToken token)
    {
        await notifications.SetBillAsync(UserId, id, request, token);
        return NoContent();
    }

    [HttpPost("reminders")]
    public Task<PersonalReminderResponse> CreateReminder(PersonalReminderRequest request, CancellationToken token)
        => notifications.SavePersonalAsync(UserId, null, request, token);

    [HttpPut("reminders/{id:guid}")]
    public Task<PersonalReminderResponse> UpdateReminder(Guid id, PersonalReminderRequest request, CancellationToken token)
        => notifications.SavePersonalAsync(UserId, id, request, token);

    [HttpDelete("reminders/{id:guid}")]
    public async Task<IActionResult> DeleteReminder(Guid id, CancellationToken token)
    {
        await notifications.DeletePersonalAsync(UserId, id, token);
        return NoContent();
    }

    [HttpPost("devices")]
    public Task<NotificationDeviceResponse> RegisterDevice(NotificationDeviceRequest request, CancellationToken token)
        => notifications.SaveDeviceAsync(UserId, request, token);

    [HttpDelete("devices/{id:guid}")]
    public async Task<IActionResult> DeleteDevice(Guid id, CancellationToken token)
    {
        await notifications.DeleteDeviceAsync(UserId, id, token);
        return NoContent();
    }
}
