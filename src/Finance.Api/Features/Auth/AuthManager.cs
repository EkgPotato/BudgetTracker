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
    IJwtTokenManager tokenManager,
    IEmailSender emailSender,
    IOptions<MailpitOptions> mailpitOptions,
    ILogger<AuthManager> logger) : IAuthManager
{
    public async Task<IdentityResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email!.Trim();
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
            logger.LogError(exception, "Failed to send registration confirmation for user {UserId}.", user!.Id);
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
            logger.LogWarning(exception, "Failed to resend confirmation for user {UserId}.", user.Id);
        }
    }

    public async Task<LoginResponse?> LoginAsync(LoginRequest request)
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

        return new LoginResponse(tokenManager.Create(user), ToResponse(user));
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
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword!, request.NewPassword!);
        if (result.Succeeded) EnsureSuccess(await users.UpdateSecurityStampAsync(user));
        return result;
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

    private static AuthUserResponse ToResponse(FinanceUser user)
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

    private string CreateConfirmationLink(string userId, string rawToken, string? newEmail = null)
    {
        if (!Uri.TryCreate(mailpitOptions.Value.FrontendUrl, UriKind.Absolute, out var frontend) ||
            frontend.Scheme is not ("http" or "https") || frontend.Query.Length > 0 || frontend.Fragment.Length > 0)
            throw new InvalidOperationException("Configure an absolute HTTP or HTTPS frontend URL.");

        var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(rawToken));
        var link = $"{frontend.AbsoluteUri.TrimEnd('/')}/auth";
        var verification = $"confirmUserId={Uri.EscapeDataString(userId)}&confirmToken={token}";
        return newEmail is null
            ? $"{link}?{verification}"
            : $"{link}#{verification}&confirmEmail={Uri.EscapeDataString(newEmail)}";
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(ValidationMessages.Get("OperationFailed"));
    }
}
