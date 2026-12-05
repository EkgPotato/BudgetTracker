using System.Net;
using System.Net.Mail;
using System.Globalization;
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

    public Task SendPasswordResetAsync(string recipient, string link, CancellationToken cancellationToken)
        => SendAsync(recipient, ValidationMessages.Get("PasswordResetEmailSubject"),
            ValidationMessages.Format("PasswordResetEmailBody", link), cancellationToken);

    public Task SendBudgetSpaceInvitationAsync(string recipient, string budgetSpaceName, string link,
        CancellationToken cancellationToken)
        => SendAsync(recipient,
            ValidationMessages.Get("BudgetInvitationEmailSubject"),
            ValidationMessages.Format("BudgetInvitationEmailBody", budgetSpaceName, link), cancellationToken);

    public Task SendReminderAsync(string recipient, string name, DateOnly dueOn, string language, string link,
        CancellationToken cancellationToken)
    {
        var culture = CultureInfo.GetCultureInfo(language == "pl" ? "pl-PL" : "en-GB");
        var date = dueOn.ToString("d MMMM yyyy", culture);
        var subject = language == "pl" ? "Podlicz · Przypomnienie" : "Podlicz · Reminder";
        var body = language == "pl" ? $"{name}\nTermin {date}\n\nOtwórz Powiadomienia w Podlicz\n{link}"
            : $"{name}\nDue {date}\n\nOpen Notifications in Podlicz\n{link}";
        return SendAsync(recipient, subject, body, cancellationToken);
    }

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
        if (!string.IsNullOrEmpty(settings.User))
            client.Credentials = new NetworkCredential(settings.User, settings.Password);
        using var message = new MailMessage(settings.From, recipient, subject, body);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        try { await client.SendMailAsync(message, timeout.Token); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SmtpException("SMTP delivery timed out.");
        }
    }
}
