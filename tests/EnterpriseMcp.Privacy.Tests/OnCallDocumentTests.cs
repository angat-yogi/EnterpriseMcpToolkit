using System.Net;
using System.Text;
using EnterpriseMcp.OnCall;

namespace EnterpriseMcp.Privacy.Tests;

public class OnCallDocumentTests
{
    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(handler(request));
        }
    }

    [Fact]
    public async Task ReadsIndexTabsAndIdentifiesApprovedAndUnapprovedLinks()
    {
        var handler = new FakeHandler(request =>
        {
            Assert.Equal("docs.googleapis.com", request.RequestUri!.Host);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"title":"On-call", "tabs":[{"documentTab":{"body":{"content":[
                      {"paragraph":{"elements":[{"textRun":{"content":"Failure ERR-4002\n", "textStyle":{"link":{"url":"https://docs.google.com/document/d/approved123/edit"}}}}]}},
                      {"table":{"tableRows":[{"tableCells":[{"content":[{"paragraph":{"elements":[{"textRun":{"content":"Review logs https://docs.google.com/document/d/plain123/edit", "textStyle":{"link":{"url":"https://docs.google.com/document/d/other123/edit"}}}}]}}]}]}]}}
                    ]}}}]}
                    """, Encoding.UTF8, "application/json")
            };
        });
        var service = new OnCallDocumentService(new HttpClient(handler), _ => Task.FromResult("fake-token"), "index123", ["approved123"]);
        var doc = await service.GetDocumentAsync();
        Assert.Equal("index123", doc.DocumentId);
        Assert.Equal("On-call", doc.Title);
        Assert.Contains("Failure ERR-4002", doc.Text);
        Assert.Contains("Review logs", doc.Text);
        Assert.Contains(doc.LinkedDocuments, x => x.DocumentId == "approved123" && x.Approved);
        Assert.Contains(doc.LinkedDocuments, x => x.DocumentId == "other123" && !x.Approved);
        Assert.Contains(doc.LinkedDocuments, x => x.DocumentId == "plain123" && !x.Approved);
        Assert.False(doc.Truncated);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task RejectsUnapprovedAndInvalidIdsBeforeAccessingTokenOrNetwork()
    {
        var handler = new FakeHandler(_ => throw new Exception("unexpected network"));
        var tokenCalls = 0;
        var service = new OnCallDocumentService(new HttpClient(handler), _ => { tokenCalls++; return Task.FromResult("fake"); }, "index123", []);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetDocumentAsync("unapproved123"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetDocumentAsync("../../other"));
        Assert.Equal(0, tokenCalls);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task ReadsApprovedLinkedDocumentAndBoundsText()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { title = "Runbook", body = new { textRun = new { content = new string('x', 30001) } } });
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        var service = new OnCallDocumentService(new HttpClient(handler), _ => Task.FromResult("fake"), "index123", ["approved123"]);
        var doc = await service.GetDocumentAsync("approved123");
        Assert.Equal(30000, doc.Text.Length);
        Assert.True(doc.Truncated);
    }

    [Fact]
    public async Task HidesGoogleErrorBody()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("private error details") });
        var service = new OnCallDocumentService(new HttpClient(handler), _ => Task.FromResult("fake"), "index123", []);
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => service.GetDocumentAsync());
        Assert.Contains("403", ex.Message);
        Assert.DoesNotContain("private error details", ex.Message);
    }
}
