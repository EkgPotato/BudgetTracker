using System.Data;
using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using Finance.Api.Configuration;
using Finance.Api.Errors;
using Finance.Api.Features.Auth.Contracts;
using Finance.Api.Services;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Finance.Localization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features.Auth;

public sealed class AuthManager(
    UserManager<FinanceUser> users,
    FinanceDbContext database,
    IOnboardingService onboardingService,
    IEmailSender emailSender,
    EmailDeliveryLimits mailLimits,
    IOptions<SmtpOptions> smtpOptions,
    ILogger<AuthManager> logger) : IAuthManager
{
    public async Task<IdentityResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email!.Trim();
        mailLimits.Require(normalizedEmail, nameof(PublicMailKind.Confirmation));
        FinanceUser? user = null;
        IdentityResult result;
        if (database.Database.IsRelational())
        {
            await using var transaction = await database.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            (user, result) = await CreateUserAsync(normalizedEmail, request.Password!, cancellationToken);
            if (result.Succeeded) await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            (user, result) = await CreateUserAsync(normalizedEmail, request.Password!, cancellationToken);
        }
        if (!result.Succeeded) return result;

        try
        {
            await SendConfirmationAsync(user!, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError("Failed to send registration confirmation for user {UserId} ({ExceptionType}).",
                user!.Id, exception.GetType().Name);
            await users.DeleteAsync(user);
            return IdentityResult.Failed(new IdentityError
            {
                Code = "EmailDeliveryFailed",
                Description = "Confirmation email delivery failed."
            });
        }
        return result;
    }

    public async Task<bool> ConfirmEmailAsync(ConfirmEmailRequest request)
    {
        var user = await users.FindByIdAsync(request.UserId!);
        if (user is null) return false;

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token!));
        }
        catch (FormatException)
        {
            return false;
        }

        if (request.NewEmail is null)
            return (await users.ConfirmEmailAsync(user, token)).Succeeded;

        // Identity verifies the token before saving the verified address, username and new security stamp together.
        var newEmail = request.NewEmail.Trim();
        user.UserName = newEmail;
        try
        {
            var result = await users.ChangeEmailAsync(user, newEmail, token);
            if (result.Errors.Any(error => error.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or
                    nameof(IdentityErrorDescriber.DuplicateUserName)))
                throw new ApiProblemException(StatusCodes.Status409Conflict, "EmailAlreadyInUse");
            return result.Succeeded;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ApiProblemException(StatusCodes.Status409Conflict, "EmailAlreadyInUse", exception);
        }
    }

    public async Task ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(request.Email!.Trim());
        if (user is null || user.EmailConfirmed) return;

        try
        {
            await SendConfirmationAsync(user, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Failed to resend confirmation for user {UserId} ({ExceptionType}).",
                user.Id, exception.GetType().Name);
        }
    }

    public async Task<FinanceUser?> LoginAsync(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email!.Trim());
        if (user is null || await users.IsLockedOutAsync(user)) return null;
        if (!await users.CheckPasswordAsync(user, request.Password!))
        {
            await users.AccessFailedAsync(user);
            return null;
        }
        await users.ResetAccessFailedCountAsync(user);
        if (!user.EmailConfirmed) return null;

        return user;
    }

    public async Task SendPasswordResetAsync(string email, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || !user.EmailConfirmed) return;
        var token = EncodeToken(await users.GeneratePasswordResetTokenAsync(user));
        var link = $"{FrontendOrigin()}/reset-password#resetUserId={Uri.EscapeDataString(user.Id)}&resetToken={token}";
        await emailSender.SendPasswordResetAsync(user.Email!, link, cancellationToken);
    }

    public async Task<string?> GetPasswordResetAccountAsync(PasswordResetLinkRequest request)
    {
        var link = await ReadPasswordResetLinkAsync(request.UserId!, request.Token!);
        if (link is not { } valid || valid.User.Email is not { } email ||
            !await users.VerifyUserTokenAsync(valid.User, PasswordResetTokenOptions.ProviderName, "ResetPassword", valid.Token))
            return null;

        var separator = email.LastIndexOf('@');
        return separator > 0 ? $"{email[0]}•••{email[separator..]}" : "•••";
    }

    public async Task<IdentityResult> ResetPasswordAsync(ResetPasswordRequest request)
    {
        var link = await ReadPasswordResetLinkAsync(request.UserId!, request.Token!);
        if (link is not { } valid)
            return IdentityResult.Failed(new IdentityError { Code = nameof(IdentityErrorDescriber.InvalidToken) });

        valid.User.LockoutEnd = null;
        valid.User.AccessFailedCount = 0;
        return await users.ResetPasswordAsync(valid.User, valid.Token, request.NewPassword!);
    }

    private async Task<(FinanceUser User, string Token)?> ReadPasswordResetLinkAsync(string userId, string encodedToken)
    {
        string token;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encodedToken)); }
        catch (FormatException) { return null; }
        var user = await users.FindByIdAsync(userId);
        return user is { EmailConfirmed: true } ? (user, token) : null;
    }

    public async Task<AuthUserResponse?> GetCurrentUserAsync(ClaimsPrincipal principal)
    {
        var user = await users.GetUserAsync(principal);
        return user is null ? null : ToResponse(user);
    }

    public async Task<AuthUserResponse?> UpdateProfileAsync(
        ClaimsPrincipal principal,
        UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return null;

        if (request.OnboardingCompleted &&
            !await database.Accounts.AnyAsync(account => account.BudgetSpace!.OwnerId == user.Id, cancellationToken))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "OnboardingAccountRequired");

        user.DisplayName = request.DisplayName!.Trim();
        user.OnboardingCompleted = request.OnboardingCompleted;
        var updateResult = await users.UpdateAsync(user);
        if (!updateResult.Succeeded)
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "OperationFailed");
        return ToResponse(user);
    }

    public async Task<AuthUserResponse?> ChangeEmailAsync(
        ClaimsPrincipal principal,
        ChangeEmailRequest request,
        CancellationToken cancellationToken)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return null;
        if (!await users.CheckPasswordAsync(user, request.CurrentPassword!))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "CurrentPasswordInvalid");

        var email = request.NewEmail!.Trim();
        if (string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "EmailUnchanged");
        var allowedCharacters = users.Options.User.AllowedUserNameCharacters;
        if (!string.IsNullOrEmpty(allowedCharacters) && email.Any(character => !allowedCharacters.Contains(character)))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "EmailInvalid");
        var existingUser = await users.FindByEmailAsync(email);
        if (existingUser is not null && existingUser.Id != user.Id)
            throw new ApiProblemException(StatusCodes.Status409Conflict, "EmailAlreadyInUse");

        mailLimits.Require(email, "EmailChange");
        var rawToken = await users.GenerateChangeEmailTokenAsync(user, email);
        try
        {
            await emailSender.SendEmailChangeConfirmationAsync(email, CreateConfirmationLink(user.Id, rawToken, email),
                cancellationToken);
        }
        catch (Exception exception) when (exception is SmtpException or InvalidOperationException or FormatException)
        {
            logger.LogWarning("Email change confirmation failed for user {UserId} ({ExceptionType}).",
                user.Id, exception.GetType().Name);
            throw new ApiProblemException(StatusCodes.Status503ServiceUnavailable, "EmailChangeFailed", exception);
        }
        return ToResponse(user);
    }

    public async Task<IdentityResult?> ChangePasswordAsync(ClaimsPrincipal principal, ChangePasswordRequest request)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return null;
        return await users.ChangePasswordAsync(user, request.CurrentPassword!, request.NewPassword!);
    }

    public async Task<AuthUserResponse?> CompleteOnboardingAsync(
        ClaimsPrincipal principal,
        CompleteOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return null;
        await onboardingService.CompleteAsync(user, request, cancellationToken);
        return ToResponse(user);
    }

    internal static AuthUserResponse ToResponse(FinanceUser user)
    {
        return new AuthUserResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.IsAdmin,
            user.DisplayName,
            user.OnboardingCompleted);
    }

    private async Task<(FinanceUser User, IdentityResult Result)> CreateUserAsync(
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        var user = new FinanceUser
        {
            UserName = email,
            Email = email,
            IsAdmin = !await users.Users.AnyAsync(cancellationToken)
        };
        return (user, await users.CreateAsync(user, password));
    }

    private async Task SendConfirmationAsync(FinanceUser user, CancellationToken cancellationToken)
    {
        var rawToken = await users.GenerateEmailConfirmationTokenAsync(user);
        await emailSender.SendConfirmationAsync(user.Email!, CreateConfirmationLink(user.Id, rawToken), cancellationToken);
    }

    private string FrontendOrigin()
    {
        if (!Uri.TryCreate(smtpOptions.Value.FrontendUrl, UriKind.Absolute, out var frontend) ||
            frontend.Scheme is not ("http" or "https") || frontend.AbsolutePath != "/" ||
            frontend.Query.Length > 0 || frontend.Fragment.Length > 0 || frontend.UserInfo.Length > 0)
            throw new InvalidOperationException("Configure an absolute HTTP or HTTPS frontend URL.");

        return frontend.GetLeftPart(UriPartial.Authority);
    }

    private string CreateConfirmationLink(string userId, string rawToken, string? newEmail = null)
    {
        var link = $"{FrontendOrigin()}/auth#confirmUserId={Uri.EscapeDataString(userId)}&confirmToken={EncodeToken(rawToken)}";
        return newEmail is null ? link : $"{link}&confirmEmail={Uri.EscapeDataString(newEmail)}";
    }

    private static string EncodeToken(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

}
