using System.Net;
using System.Security.Claims;
using EnterpriseMcp.Host.Security;
using EnterpriseMcp.OnCall;
using Microsoft.AspNetCore.Http;

namespace EnterpriseMcp.Privacy.Tests;

public class UserGoogleTokenProviderTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(response(request));
    }

    private static DefaultHttpContext Context(string user, string token)
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", user)], "test"));
        context.Request.Headers.Authorization = "Bearer " + token;
        return context;
    }

    [Fact]
    public async Task UsesEachRequestsOwnBearerToken()
    {
        var accessor = new HttpContextAccessor();
        var http = new HttpClient(new Handler(request =>
        {
            var value = request.Headers.Authorization?.Parameter;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(value == "first" ? "{\"access_token\":\"google-first\"}" : "{\"access_token\":\"google-second\"}") };
        }));
        var provider = new UserGoogleTokenProvider(http, accessor, new Uri("https://issuer.example/broker/google/token"));
        accessor.HttpContext = Context("first-user", "first");
        Assert.Equal("google-first", await provider.GetAccessTokenAsync());
        accessor.HttpContext = Context("second-user", "second");
        Assert.Equal("google-second", await provider.GetAccessTokenAsync());
    }

    [Fact]
    public async Task DeniedBrokerResponseDoesNotExposeItsBodyOrFallBack()
    {
        var accessor = new HttpContextAccessor { HttpContext = Context("user", "bearer") };
        var provider = new UserGoogleTokenProvider(new HttpClient(new Handler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
            { Content = new StringContent("secret server response") })), accessor, new Uri("https://issuer.example/broker/google/token"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => provider.GetAccessTokenAsync());
        Assert.DoesNotContain("secret server response", error.Message);
    }

    [Fact]
    public async Task AnonymousRequestDoesNotContactBroker()
    {
        var called = false;
        var provider = new UserGoogleTokenProvider(new HttpClient(new Handler(_ => { called = true; return new HttpResponseMessage(HttpStatusCode.OK); })),
            new HttpContextAccessor { HttpContext = new DefaultHttpContext() }, new Uri("https://issuer.example/broker/google/token"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.GetAccessTokenAsync());
        Assert.False(called);
    }

    [Fact]
    public async Task DocumentReadUsesCurrentUsersGoogleTokenAndPreservesGoogleDenial()
    {
        var accessor = new HttpContextAccessor();
        var broker = new HttpClient(new Handler(request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(request.Headers.Authorization!.Parameter == "first" ? "{\"access_token\":\"google-first\"}" : "{\"access_token\":\"google-second\"}")
        }));
        var docs = new HttpClient(new Handler(request => request.Headers.Authorization!.Parameter == "google-first"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"title\":\"Test document\"}") }
            : new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("private details") }));
        var provider = new UserGoogleTokenProvider(broker, accessor, new Uri("https://issuer.example/broker/google/token"));
        var service = new OnCallDocumentService(docs, provider.GetAccessTokenAsync, "test-document", []);

        accessor.HttpContext = Context("first-user", "first");
        Assert.Equal("Test document", (await service.GetDocumentAsync()).Title);
        accessor.HttpContext = Context("second-user", "second");
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => service.GetDocumentAsync());
        Assert.Contains("403", error.Message);
        Assert.DoesNotContain("private details", error.Message);
    }
}
