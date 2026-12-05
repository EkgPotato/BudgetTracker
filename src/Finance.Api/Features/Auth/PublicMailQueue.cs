using System.Globalization;
using System.Threading.Channels;
using Finance.Api.Features.Auth.Contracts;

namespace Finance.Api.Features.Auth;

public sealed class PublicMailQueue(IServiceScopeFactory scopes, ILogger<PublicMailQueue> logger) : BackgroundService
{
    private readonly Channel<MailRequest> queue = Channel.CreateBounded<MailRequest>(new BoundedChannelOptions(100)
    {
        SingleReader = true
    });

    public bool TryEnqueue(string address, PublicMailKind kind) =>
        queue.Writer.TryWrite(new MailRequest(address, kind, CultureInfo.CurrentUICulture));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in queue.Reader.ReadAllAsync(stoppingToken))
        {
            var previous = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = request.Culture;
                await using var scope = scopes.CreateAsyncScope();
                var auth = scope.ServiceProvider.GetRequiredService<IAuthManager>();
                if (request.Kind == PublicMailKind.PasswordReset)
                    await auth.SendPasswordResetAsync(request.Address, stoppingToken);
                else
                    await auth.ResendConfirmationAsync(new ResendConfirmationRequest(request.Address), stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("A public account email failed ({ExceptionType}).", exception.GetType().Name);
            }
            finally { CultureInfo.CurrentUICulture = previous; }
        }
    }

    private sealed record MailRequest(string Address, PublicMailKind Kind, CultureInfo Culture);
}

public enum PublicMailKind { Confirmation, PasswordReset }
