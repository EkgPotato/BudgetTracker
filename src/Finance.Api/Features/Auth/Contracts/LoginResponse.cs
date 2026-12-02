namespace Finance.Api.Features.Auth.Contracts;

public sealed record LoginResponse(string AccessToken, AuthUserResponse User);
