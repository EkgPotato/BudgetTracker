namespace Finance.Api.Features.Auth.Contracts;

public sealed record RegisterRequest(string? Email, string? Password);
