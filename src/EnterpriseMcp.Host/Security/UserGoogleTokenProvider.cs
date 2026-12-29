using System.Net.Http.Headers;
using System.Text.Json;

namespace EnterpriseMcp.Host.Security;

// This provider is not registered for tool use until per-user consent and token
// storage have been configured and verified. It never falls back to shared credentials.
public sealed class UserGoogleTokenProvider(HttpClient http, IHttpContextAccessor contexts, Uri brokerEndpoint)
{
    private const int MaxResponseBytes = 32 * 1024;

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        var context = contexts.HttpContext;
        if (context?.User.Identity?.IsAuthenticated != true ||
            !AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var bearer) ||
            !string.Equals(bearer.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(bearer.Parameter))
            throw new InvalidOperationException("A signed-in user is required for Google access.");

        using var request = new HttpRequestMessage(HttpMethod.Get, brokerEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer.Parameter);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Per-user Google authorization is unavailable. Sign in and grant access again.");
        if (response.Content.Headers.ContentLength > MaxResponseBytes)
            throw new InvalidOperationException("The identity provider response is too large.");
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[4096];
        int count;
        while ((count = await input.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + count > MaxResponseBytes)
                throw new InvalidOperationException("The identity provider response is too large.");
            buffer.Write(chunk, 0, count);
        }
        buffer.Position = 0;
        try
        {
            using var json = await JsonDocument.ParseAsync(buffer, cancellationToken: cancellationToken);
            if (json.RootElement.ValueKind == JsonValueKind.Object &&
                json.RootElement.TryGetProperty("access_token", out var token) && token.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(token.GetString()))
                return token.GetString()!;
        }
        catch (JsonException) { }
        throw new InvalidOperationException("The identity provider did not return a usable Google access token.");
    }
}
