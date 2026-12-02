namespace Finance.Api.Features.Auth.Contracts;

public sealed record UpdateProfileRequest(string? DisplayName, bool OnboardingCompleted);
