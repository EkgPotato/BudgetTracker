namespace Finance.Api.Features.Auth.Contracts;

public sealed record LoginRequest(string? Email, string? Password);
