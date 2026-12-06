using Finance.Api.Features.Auth.Contracts;
using Finance.Api.Errors;
using Finance.Localization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Finance.Api.Features.Auth;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthManager manager, AuthRequestValidator validator, BrowserSessions sessions,
    IAntiforgery antiforgery, PublicMailQueue mailQueue, EmailDeliveryLimits mailLimits) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("csrf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Csrf() => Ok(new { requestToken = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [AllowAnonymous]
    [HttpPost("register")]
    [EnableRateLimiting("public-email")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        var result = await manager.RegisterAsync(request, cancellationToken);
        return result.Succeeded
            ? Accepted(new { message = ValidationMessages.Get("ConfirmationEmailSent") })
            : ValidationProblem(new ValidationProblemDetails(
                IdentityErrorLocalizer.ToValidationErrors(result.Errors)));
    }

    [AllowAnonymous]
    [HttpPost("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailRequest request)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (!await manager.ConfirmEmailAsync(request))
            return Problem(detail: ValidationMessages.Get("ConfirmationLinkInvalid"), statusCode: StatusCodes.Status400BadRequest);

        return Ok(new { message = ValidationMessages.Get(request.NewEmail is null ? "EmailConfirmed" : "EmailChanged") });
    }

    [AllowAnonymous]
    [HttpPost("resend-confirmation")]
    [EnableRateLimiting("public-email")]
    public IActionResult ResendConfirmation(ResendConfirmationRequest request)
        => QueueMail(request, PublicMailKind.Confirmation, "ConfirmationEmailResent");

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [EnableRateLimiting("public-email")]
    public IActionResult ForgotPassword(ResendConfirmationRequest request)
        => QueueMail(request, PublicMailKind.PasswordReset, "PasswordResetRequested");

    private IActionResult QueueMail(ResendConfirmationRequest request, PublicMailKind kind, string messageKey)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (mailLimits.TryAcquire(request.Email!, kind.ToString()) && !mailQueue.TryEnqueue(request.Email!, kind))
            throw new ApiProblemException(StatusCodes.Status429TooManyRequests, "RateLimitExceeded");
        return Accepted(new { message = ValidationMessages.Get(messageKey) });
    }

    [AllowAnonymous]
    [EnableRateLimiting("reset-link")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("reset-password/link")]
    public async Task<IActionResult> PasswordResetLink(PasswordResetLinkRequest request)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        var maskedEmail = await manager.GetPasswordResetAccountAsync(request);
        return maskedEmail is null
            ? Problem(detail: ValidationMessages.Get("PasswordResetLinkInvalid"), statusCode: StatusCodes.Status400BadRequest)
            : Ok(new { maskedEmail });
    }

    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        var result = await manager.ResetPasswordAsync(request);
        return result.Succeeded
            ? NoContent()
            : ValidationProblem(new ValidationProblemDetails(IdentityErrorLocalizer.ToValidationErrors(result.Errors)));
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<AuthUserResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        var user = await manager.LoginAsync(request);
        if (user is null) return Unauthorized();
        await sessions.SignInAsync(HttpContext, user, cancellationToken);
        return Ok(AuthManager.ToResponse(user));
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await sessions.SignOutAsync(HttpContext, cancellationToken);
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<AuthUserResponse>> Me()
    {
        var response = await manager.GetCurrentUserAsync(User);
        return response is null ? Unauthorized() : Ok(response);
    }

    [Authorize]
    [HttpPut("profile")]
    public async Task<ActionResult<AuthUserResponse>> UpdateProfile(UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        var response = await manager.UpdateProfileAsync(User, request, cancellationToken);
        return response is null ? Unauthorized() : Ok(response);
    }

    [Authorize]
    [HttpPut("email")]
    [EnableRateLimiting("authenticated-email")]
    public async Task<ActionResult<AuthUserResponse>> ChangeEmail(ChangeEmailRequest request,
        CancellationToken cancellationToken)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        var response = await manager.ChangeEmailAsync(User, request, cancellationToken);
        return response is null ? Unauthorized() : Accepted(response);
    }

    [Authorize]
    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        var result = await manager.ChangePasswordAsync(User, request);
        if (result is null) return Unauthorized();
        return result.Succeeded
            ? NoContent()
            : ValidationProblem(new ValidationProblemDetails(
                IdentityErrorLocalizer.ToValidationErrors(result.Errors)));
    }

    [Authorize]
    [HttpPost("onboarding")]
    public async Task<ActionResult<AuthUserResponse>> CompleteOnboarding(CompleteOnboardingRequest request,
        CancellationToken cancellationToken)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        var response = await manager.CompleteOnboardingAsync(User, request, cancellationToken);
        return response is null ? Unauthorized() : Ok(response);
    }
}
