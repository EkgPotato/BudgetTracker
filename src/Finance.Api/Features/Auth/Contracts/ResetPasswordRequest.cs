namespace Finance.Api.Features.Auth.Contracts;

public sealed record ResetPasswordRequest(string? UserId, string? Token, string? NewPassword);
