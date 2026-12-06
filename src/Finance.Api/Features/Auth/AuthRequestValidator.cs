using System.ComponentModel.DataAnnotations;
using Finance.Api.Features.Auth.Contracts;
using Finance.Api.Validators;
using Finance.Domain.Enums;
using Finance.Localization;

namespace Finance.Api.Features.Auth;

public sealed class AuthRequestValidator
{
    private static readonly EmailAddressAttribute EmailAddress = new();

    public Dictionary<string, string[]> Validate(RegisterRequest request)
    {
        return ValidateCredentials(request.Email, request.Password);
    }

    public Dictionary<string, string[]> Validate(LoginRequest request)
    {
        return ValidateCredentials(request.Email, request.Password);
    }

    public Dictionary<string, string[]> Validate(ConfirmEmailRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.UserId))
            errors["userId"] = [ValidationMessages.Get("UserIdRequired")];
        if (string.IsNullOrWhiteSpace(request.Token))
            errors["token"] = [ValidationMessages.Get("TokenRequired")];
        if (request.NewEmail is not null && !IsValidEmail(request.NewEmail))
            errors["newEmail"] = [ValidationMessages.Get("EmailInvalid")];
        return errors;
    }

    public Dictionary<string, string[]> Validate(ResendConfirmationRequest request)
    {
        return request.Email is not string email || !IsValidEmail(email)
            ? new Dictionary<string, string[]> { ["email"] = [ValidationMessages.Get("EmailInvalid")] }
            : new Dictionary<string, string[]>();
    }

    public Dictionary<string, string[]> Validate(ResetPasswordRequest request)
    {
        var errors = Validate(new PasswordResetLinkRequest(request.UserId, request.Token));
        if (string.IsNullOrWhiteSpace(request.NewPassword))
            errors["newPassword"] = [ValidationMessages.Get("PasswordRequired")];
        else if (request.NewPassword.Length < 8)
            errors["newPassword"] = [ValidationMessages.Format("PasswordTooShort", 8)];
        return errors;
    }

    public Dictionary<string, string[]> Validate(PasswordResetLinkRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.UserId) || request.UserId.Length > 450)
            errors["userId"] = [ValidationMessages.Get("UserIdRequired")];
        if (string.IsNullOrWhiteSpace(request.Token) || request.Token.Length > 2048)
            errors["token"] = [ValidationMessages.Get("TokenRequired")];
        return errors;
    }

    public Dictionary<string, string[]> Validate(UpdateProfileRequest request)
    {
        return !InputLimits.IsValidName(request.DisplayName)
            ? new Dictionary<string, string[]> { ["displayName"] = [ValidationMessages.Get("DisplayNameRequired")] }
            : new Dictionary<string, string[]>();
    }

    public Dictionary<string, string[]> Validate(ChangeEmailRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.NewEmail))
            errors["newEmail"] = [ValidationMessages.Get("EmailRequired")];
        else if (!IsValidEmail(request.NewEmail))
            errors["newEmail"] = [ValidationMessages.Get("EmailInvalid")];
        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
            errors["currentPassword"] = [ValidationMessages.Get("PasswordRequired")];
        return errors;
    }

    public Dictionary<string, string[]> Validate(ChangePasswordRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
            errors["currentPassword"] = [ValidationMessages.Get("PasswordRequired")];
        if (string.IsNullOrWhiteSpace(request.NewPassword))
            errors["newPassword"] = [ValidationMessages.Get("PasswordRequired")];
        else if (request.NewPassword.Length < 8)
            errors["newPassword"] = [ValidationMessages.Format("PasswordTooShort", 8)];
        return errors;
    }

    public Dictionary<string, string[]> Validate(CompleteOnboardingRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (!InputLimits.IsValidName(request.DisplayName))
            errors["displayName"] = [ValidationMessages.Get("DisplayNameRequired")];
        if (!InputLimits.IsValidName(request.BudgetSpaceName))
            errors["budgetSpaceName"] = [ValidationMessages.Get("BudgetSpaceNameRequired")];
        if (!InputLimits.IsValidName(request.AccountName))
            errors["accountName"] = [ValidationMessages.Get("AccountNameRequired")];
        if (!InputLimits.IsValidAmount(request.OpeningBalance))
            errors["openingBalance"] = [ValidationMessages.Get("OpeningBalanceNonNegative")];
        if (request.AccountType is not (AccountType.Bank or AccountType.Savings))
            errors["accountType"] = [ValidationMessages.Get("OperationFailed")];
        return errors;
    }

    private static bool IsValidEmail(string email)
    {
        var trimmed = email.Trim();
        return trimmed.Length is > 0 and <= 256 && EmailAddress.IsValid(trimmed);
    }

    private static Dictionary<string, string[]> ValidateCredentials(string? email, string? password)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(email))
            errors["email"] = [ValidationMessages.Get("EmailRequired")];
        if (string.IsNullOrWhiteSpace(password))
            errors["password"] = [ValidationMessages.Get("PasswordRequired")];
        return errors;
    }
}
