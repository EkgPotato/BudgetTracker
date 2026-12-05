using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Finance.Tests;

internal sealed class CookieAndCsrfHandler : DelegatingHandler
{
    private readonly CookieContainer cookies = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Head && request.Method != HttpMethod.Options)
        {
            using var csrfRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(request.RequestUri!, "/api/auth/csrf"));
            using var csrfResponse = await SendWithCookiesAsync(csrfRequest, token);
            csrfResponse.EnsureSuccessStatusCode();
            var body = await csrfResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: token);
            request.Headers.Add("X-CSRF-TOKEN", body.GetProperty("requestToken").GetString());
        }
        return await SendWithCookiesAsync(request, token);
    }

    private async Task<HttpResponseMessage> SendWithCookiesAsync(HttpRequestMessage request, CancellationToken token)
    {
        var uri = request.RequestUri!;
        var cookie = cookies.GetCookieHeader(uri);
        if (cookie.Length > 0) request.Headers.TryAddWithoutValidation("Cookie", cookie);
        var response = await base.SendAsync(request, token);
        if (response.Headers.TryGetValues("Set-Cookie", out var received))
            foreach (var value in received)
                cookies.SetCookies(uri, value);
        return response;
    }
}
