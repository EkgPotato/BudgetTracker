namespace Finance.Api.Features.Auth.Contracts;

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);
