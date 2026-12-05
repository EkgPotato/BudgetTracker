namespace Finance.Api.Configuration;

public sealed class MailpitOptions
{
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; }
    public string From { get; init; } = string.Empty;
    public string FrontendUrl { get; init; } = string.Empty;
    public bool UseSsl { get; init; }
    public string User { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public int TimeoutSeconds { get; init; } = 15;
}
