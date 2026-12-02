using Finance.Infrastructure.Identity;

namespace Finance.Api.Features.Auth;

public interface IJwtTokenManager
{
    string Create(FinanceUser user);
}
