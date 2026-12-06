using System.Net;
using System.Net.Mail;
using System.Globalization;
using System.Net.Mime;
using System.Text;
using Finance.Api.Configuration.Smtp;
using Finance.Api.Services;
using Finance.Localization;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features;

public sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public Task SendConfirmationAsync(string recipient, string link, CancellationToken cancellationToken)
        => SendLocalizedAsync(recipient, "ConfirmationEmail", link, cancellationToken);

    public Task SendEmailChangeConfirmationAsync(string recipient, string link, CancellationToken cancellationToken)
        => SendLocalizedAsync(recipient, "ChangeEmailConfirmation", link, cancellationToken);

    public Task SendPasswordResetAsync(string recipient, string link, CancellationToken cancellationToken)
        => SendLocalizedAsync(recipient, "PasswordResetEmail", link, cancellationToken);

    public Task SendBudgetSpaceInvitationAsync(string recipient, string budgetSpaceName, string link,
        CancellationToken cancellationToken)
        => SendLocalizedAsync(recipient, "BudgetInvitationEmail", link, cancellationToken, budgetSpaceName);

    private Task SendLocalizedAsync(string recipient, string key, string link, CancellationToken token,
        params object[] arguments) =>
        SendAsync(recipient, ValidationMessages.Get(key + "Subject"),
            ValidationMessages.Format(key + "Body", arguments), ValidationMessages.Get(key + "Action"), link,
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, token);

    public Task SendReminderAsync(string recipient, string name, DateOnly dueOn, string language, string link,
        CancellationToken cancellationToken)
    {
        var culture = CultureInfo.GetCultureInfo(language == "pl" ? "pl-PL" : "en-GB");
        var date = dueOn.ToString("d MMMM yyyy", culture);
        var subject = language == "pl" ? "Podlicz · Przypomnienie" : "Podlicz · Reminder";
        var body = language == "pl" ? $"{name}\nTermin {date}" : $"{name}\nDue {date}";
        var action = language == "pl" ? "Otwórz powiadomienia" : "Open notifications";
        return SendAsync(recipient, subject, body, action, link, language, cancellationToken);
    }

    private async Task SendAsync(string recipient, string subject, string body, string action, string link,
        string language, CancellationToken cancellationToken)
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
        var logo = new Uri(new Uri(settings.FrontendUrl), "/podlicz/app-icon-192.png").AbsoluteUri;
        using var message = new MailMessage(settings.From, recipient)
        {
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            Body = $"{body}\n\n{action}\n{link}",
            BodyEncoding = Encoding.UTF8
        };
        message.Headers.Add("X-Mailgun-Track-Clicks", "no");
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
            RenderHtml(subject, body, action, link, language, logo), Encoding.UTF8, MediaTypeNames.Text.Html));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        try { await client.SendMailAsync(message, timeout.Token); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SmtpException("SMTP delivery timed out.");
        }
    }

    private static string RenderHtml(string subject, string body, string action, string link, string language, string logo) =>
        $"""
        <!doctype html>
        <html lang="{WebUtility.HtmlEncode(language)}">
        <body style="margin:0;background:#eef7ff;color:#133257;font:16px/1.5 Arial,sans-serif">
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr><td align="center" style="padding:24px 12px">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background:#fff;border:1px solid #c8dbee;border-radius:12px">
              <tr><td style="padding:24px 28px;border-bottom:1px solid #e3edf6">
                <img src="{WebUtility.HtmlEncode(logo)}" alt="" width="36" height="36" style="vertical-align:middle">
                <strong style="vertical-align:middle;font-size:23px;margin-left:8px">Podlicz</strong>
              </td></tr>
              <tr><td style="padding:24px 28px 32px">
                <h1 style="font-size:23px;line-height:1.3;margin:0 0 16px">{WebUtility.HtmlEncode(subject)}</h1>
                <p style="margin:0 0 22px">{WebUtility.HtmlEncode(body).Replace("\n", "<br>")}</p>
                <a href="{WebUtility.HtmlEncode(link)}" style="display:inline-block;background:#133257;border-radius:8px;color:#fff;padding:10px 18px;font-weight:bold;text-decoration:none">{WebUtility.HtmlEncode(action)}</a>
              </td></tr>
            </table>
          </td></tr></table>
        </body>
        </html>
        """;
}
