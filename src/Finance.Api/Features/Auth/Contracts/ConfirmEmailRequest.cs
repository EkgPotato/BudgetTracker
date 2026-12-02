namespace Finance.Api.Features.Auth.Contracts;

public sealed record ConfirmEmailRequest(string? UserId, string? Token, string? NewEmail = null);
