namespace Finance.Api.Configuration.Smtp;

/// <summary>Contains SMTP connection settings and the frontend origin used in emails.</summary>
public sealed class SmtpOptions
{
    /// <summary>Gets the sender email address.</summary>
    public string From { get; init; } = string.Empty;

    /// <summary>Gets the frontend origin used to construct links in emails.</summary>
    public string FrontendUrl { get; init; } = string.Empty;

    /// <summary>Gets the SMTP server host.</summary>
    public string Host { get; init; } = string.Empty;

    /// <summary>Gets the SMTP authentication password.</summary>
    public string Password { get; init; } = string.Empty;

    /// <summary>Gets the SMTP server port.</summary>
    public int Port { get; init; }

    /// <summary>Gets the email delivery timeout in seconds.</summary>
    public int TimeoutSeconds { get; init; } = 15;

    /// <summary>Gets whether the SMTP connection uses STARTTLS.</summary>
    public bool UseSsl { get; init; }

    /// <summary>Gets the SMTP authentication user name.</summary>
    public string User { get; init; } = string.Empty;
}