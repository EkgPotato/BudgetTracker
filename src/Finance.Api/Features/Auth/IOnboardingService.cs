using Finance.Api.Features.Auth.Contracts;
using Finance.Infrastructure.Identity;

namespace Finance.Api.Features.Auth;

public interface IOnboardingService
{
    Task CompleteAsync(FinanceUser user, CompleteOnboardingRequest request, CancellationToken cancellationToken);
}
