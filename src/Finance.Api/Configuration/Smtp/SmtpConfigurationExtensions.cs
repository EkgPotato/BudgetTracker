namespace Finance.Api.Configuration.Smtp;

/// <summary>Registers SMTP settings for the current environment.</summary>
public static class SmtpConfigurationExtensions
{
    /// <summary>Binds SMTP or Mailpit settings and enables startup validation.</summary>
    public static IServiceCollection AddSmtpOptions(this IServiceCollection services, IConfiguration configuration, bool production)
    {
        var section = configuration.GetSection(production ? ConfigurationStrings.Smtp : ConfigurationStrings.Mailpit);
        services.AddOptions<SmtpOptions>()
            .Bind(section)
            .Validate(options => !production || IsValidProductionConfiguration(options), ConfigurationStrings.SmtpInvalid)
            .ValidateOnStart();
        return services;
    }

    /// <summary>Checks that production email uses authenticated STARTTLS and a valid HTTPS frontend origin.</summary>
    private static bool IsValidProductionConfiguration(SmtpOptions options)
    {
        if (options is not { UseSsl: true, Port: > 0 and <= 65535, TimeoutSeconds: > 0 })
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(options.User) || string.IsNullOrWhiteSpace(options.Password)
            || string.IsNullOrWhiteSpace(options.Host) || string.IsNullOrWhiteSpace(options.From))
        {
            return false;
        }

        if (options.Host.Equals(ConfigurationStrings.Mailpit, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!Uri.TryCreate(options.FrontendUrl, UriKind.Absolute, out var origin))
        {
            return false;
        }

        return origin is { Scheme: ConfigurationStrings.HttpsScheme, AbsolutePath: ConfigurationStrings.RootPath,
            UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 };
    }
}