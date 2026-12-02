namespace Finance.Api.Features.Auth.Contracts;

public sealed record AuthUserResponse(
    string Id,
    string Email,
    bool IsAdmin,
    string? DisplayName,
    bool OnboardingCompleted);
