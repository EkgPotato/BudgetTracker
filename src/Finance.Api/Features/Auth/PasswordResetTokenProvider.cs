using Finance.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features.Auth;

public sealed class PasswordResetTokenOptions : DataProtectionTokenProviderOptions
{
    public const string ProviderName = "PodliczPasswordReset";

    public PasswordResetTokenOptions()
    {
        Name = ProviderName;
        TokenLifespan = TimeSpan.FromHours(1);
    }
}

public sealed class PasswordResetTokenProvider(
    IDataProtectionProvider protection,
    IOptions<PasswordResetTokenOptions> options,
    ILogger<DataProtectorTokenProvider<FinanceUser>> logger)
    : DataProtectorTokenProvider<FinanceUser>(protection, options, logger);
