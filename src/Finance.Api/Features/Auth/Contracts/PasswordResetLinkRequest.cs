namespace Finance.Api.Features.Auth.Contracts;

public sealed record PasswordResetLinkRequest(string? UserId, string? Token);
