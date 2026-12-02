using System.Net.Mail;
using Finance.Api.Configuration;
using Finance.Api.Services;
using Finance.Localization;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features;

public sealed class SmtpEmailSender(IOptions<MailpitOptions> options) : IEmailSender
{
    public Task SendConfirmationAsync(string recipient, string link, CancellationToken cancellationToken)
        => SendAsync(recipient,
            ValidationMessages.Get("ConfirmationEmailSubject"),
            ValidationMessages.Format("ConfirmationEmailBody", link), cancellationToken);

    public Task SendEmailChangeConfirmationAsync(string recipient, string link, CancellationToken cancellationToken)
        => SendAsync(recipient,
            ValidationMessages.Get("ChangeEmailConfirmationSubject"),
            ValidationMessages.Format("ChangeEmailConfirmationBody", link), cancellationToken);

    public Task SendBudgetSpaceInvitationAsync(string recipient, string budgetSpaceName, string link,
        CancellationToken cancellationToken)
        => SendAsync(recipient,
            ValidationMessages.Get("BudgetInvitationEmailSubject"),
            ValidationMessages.Format("BudgetInvitationEmailBody", budgetSpaceName, link), cancellationToken);

    private async Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.From))
            throw new InvalidOperationException(ValidationMessages.Get("SmtpConfigurationInvalid"));
        if (settings.TimeoutSeconds <= 0)
            throw new InvalidOperationException(ValidationMessages.Get("SmtpTimeoutInvalid"));

        using var client = new SmtpClient(settings.Host, settings.Port)
            {
                EnableSsl = settings.UseSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = checked(settings.TimeoutSeconds * 1_000)
            };
        using var message = new MailMessage(settings.From, recipient, subject, body);
        await client.SendMailAsync(message, cancellationToken);
    }
}
