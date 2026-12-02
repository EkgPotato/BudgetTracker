namespace Finance.Api.Features.Auth.Contracts;

public sealed record ChangeEmailRequest(string? NewEmail, string? CurrentPassword);
