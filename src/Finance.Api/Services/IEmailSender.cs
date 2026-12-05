namespace Finance.Api.Services;

public interface IEmailSender
{
    Task SendConfirmationAsync(string recipient, string link, CancellationToken cancellationToken);
    Task SendEmailChangeConfirmationAsync(string recipient, string link, CancellationToken cancellationToken);
    Task SendPasswordResetAsync(string recipient, string link, CancellationToken cancellationToken);
    Task SendBudgetSpaceInvitationAsync(string recipient, string budgetSpaceName, string link,
        CancellationToken cancellationToken);
    Task SendReminderAsync(string recipient, string name, DateOnly dueOn, string language, string link,
        CancellationToken cancellationToken);
}
