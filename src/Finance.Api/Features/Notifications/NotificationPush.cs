using System.Net;
using System.Text.Json;
using Finance.Infrastructure.Data;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features.Notifications;

public sealed class NotificationPushOptions
{
    public string PublicKey { get; set; } = string.Empty;
    public string PrivateKey { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;

    public bool IsConfigured => NotificationPush.IsSubscriptionKey(PublicKey, 65) &&
        NotificationPush.IsSubscriptionKey(PrivateKey, 32) &&
        Uri.TryCreate(Subject, UriKind.Absolute, out var subject) && subject.Scheme is "mailto" or "https";
}

public sealed class NotificationPush(HttpClient http, IOptions<NotificationPushOptions> configuration)
{
    internal static bool IsTrustedEndpoint(string? endpoint)
    {
        if (endpoint is null or { Length: > 2048 } || !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0)
            return false;

        var host = uri.IdnHost.ToLowerInvariant();
        return host is "fcm.googleapis.com" or "updates.push.services.mozilla.com" ||
            host.EndsWith(".push.apple.com", StringComparison.Ordinal) ||
            host.EndsWith(".notify.windows.com", StringComparison.Ordinal);
    }

    internal static bool IsSubscriptionKey(string? value, int expectedBytes)
    {
        if (value is null or { Length: 0 or > 100 } ||
            value.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')))
            return false;
        try
        {
            var bytes = WebEncoders.Base64UrlDecode(value);
            return bytes.Length == expectedBytes && (expectedBytes != 65 || bytes[0] == 4);
        }
        catch (FormatException) { return false; }
    }

    public async Task<PushResult> SendAsync(NotificationDevice device, string language, string deliveryId, int ttl,
        CancellationToken token)
    {
        if (!IsTrustedEndpoint(device.Endpoint)) return PushResult.Expired;

        var options = configuration.Value;
        var client = new PushServiceClient(http) { AutoRetryAfter = false };
        var subscription = new PushSubscription
        {
            Endpoint = device.Endpoint,
            Keys = new Dictionary<string, string> { ["p256dh"] = device.PublicKey, ["auth"] = device.Auth }
        };
        using var authentication = new VapidAuthentication(options.PublicKey, options.PrivateKey) { Subject = options.Subject };
        var payload = JsonSerializer.Serialize(new
        {
            body = language == "pl" ? "Masz przypomnienie w Podlicz." : "You have a reminder in Podlicz.",
            tag = deliveryId
        });
        var message = new PushMessage(payload) { TimeToLive = ttl, Topic = deliveryId[..32] };
        try { await client.RequestPushMessageDeliveryAsync(subscription, message, authentication, token); }
        catch (PushServiceClientException exception) when (exception.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return PushResult.Expired;
        }
        catch (PushServiceClientException exception) when ((int)exception.StatusCode is >= 400 and < 500 &&
            exception.StatusCode is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests))
        {
            return PushResult.Rejected;
        }
        return PushResult.Sent;
    }
}

public enum PushResult { Sent, Expired, Rejected }
