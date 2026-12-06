namespace Finance.Api.Configuration;

/// <summary>Defines configuration keys, policy names, and validation messages.</summary>
internal static class ConfigurationStrings
{
    /// <summary>Identifies the anonymous rate-limit partition.</summary>
    public const string Anonymous = "anonymous";

    /// <summary>Identifies the authentication rate-limit configuration section.</summary>
    public const string AuthRateLimits = "AuthRateLimits";

    /// <summary>Describes invalid authentication rate limits.</summary>
    public const string AuthRateLimitsInvalid = "Auth rate limits must be positive.";

    /// <summary>Identifies the authenticated email request policy.</summary>
    public const string AuthenticatedEmailPolicy = "authenticated-email";

    /// <summary>Identifies the error code extension in a problem response.</summary>
    public const string Code = "code";

    /// <summary>Identifies the required production frontend URI scheme.</summary>
    public const string HttpsScheme = "https";

    /// <summary>Identifies the login rate-limit policy.</summary>
    public const string LoginPolicy = "login";

    /// <summary>Identifies the local mail configuration section and host.</summary>
    public const string Mailpit = "Mailpit";

    /// <summary>Identifies the public email request policy.</summary>
    public const string PublicEmailPolicy = "public-email";

    /// <summary>Identifies a rate-limit error message.</summary>
    public const string RateLimitExceeded = "RateLimitExceeded";

    /// <summary>Identifies the password reset link policy.</summary>
    public const string ResetLinkPolicy = "reset-link";

    /// <summary>Identifies the root path required for the frontend origin.</summary>
    public const string RootPath = "/";

    /// <summary>Identifies the production SMTP configuration section.</summary>
    public const string Smtp = "Smtp";

    /// <summary>Describes invalid production SMTP configuration.</summary>
    public const string SmtpInvalid = "Configure an authenticated STARTTLS SMTP service and a public HTTPS origin for production.";

    /// <summary>Identifies requests whose client address is unavailable.</summary>
    public const string Unknown = "unknown";
}