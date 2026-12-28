using System.Net;
using System.Text;
using System.Text.Json;
using EnterpriseMcp.OnCall;

namespace EnterpriseMcp.Privacy.Tests;

public class OnCallUpdateTests
{
    private sealed class FakeHandler : HttpMessageHandler
    {
        public int Gets { get; private set; }
        public int Posts { get; private set; }
        public string? Body { get; private set; }
        public HttpStatusCode PostStatus { get; set; } = HttpStatusCode.OK;
        public string PostResponse { get; set; } = "{}";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("docs.googleapis.com", request.RequestUri!.Host);
            if (request.Method == HttpMethod.Get)
            {
                Gets++;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""
                    {"title":"On-call","revisionId":"revision-1","tabs":[{"tabProperties":{"tabId":"tab-1"},"documentTab":{"body":{"content":[{"paragraph":{"elements":[{"textRun":{"content":"Current runbook"}}]}}]}}}]}
                    """, Encoding.UTF8, "application/json") };
            }
            Posts++;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(PostStatus) { Content = new StringContent(PostResponse) };
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task ReplaceReportsActualNumberOfChanges(int changed)
    {
        var (service, handler, _) = MakeService();
        handler.PostResponse = JsonSerializer.Serialize(new { replies = new[] { new { replaceAllText = new { occurrencesChanged = changed } } } });
        var preview = await service.PreviewAsync(null, "replace", "missing", "new");
        var result = await service.ApplyAsync(preview.PreviewId);
        Assert.Contains($"{changed} replacement(s)", result.Status);
    }

    private static (OnCallDocumentUpdateService Service, FakeHandler Handler, Func<int> TokenCalls) MakeService(bool enabled = true, bool allowed = true)
    {
        var handler = new FakeHandler();
        var client = new HttpClient(handler);
        var reader = new OnCallDocumentService(client, _ => Task.FromResult("read-token"), "index123", []);
        var tokenCalls = 0;
        var service = new OnCallDocumentUpdateService(reader, client, _ => { tokenCalls++; return Task.FromResult("edit-token"); }, enabled, allowed ? ["index123"] : []);
        return (service, handler, () => tokenCalls);
    }

    [Fact]
    public async Task PreviewDoesNotWriteAndApplyUsesExactRevisionAndFirstTabOnce()
    {
        var (service, handler, tokenCalls) = MakeService();
        var preview = await service.PreviewAsync(null, "append", null, "\nNew action");
        Assert.Equal(0, handler.Posts);
        Assert.Equal(0, tokenCalls());
        Assert.Equal("index123", preview.DocumentId);
        var result = await service.ApplyAsync(preview.PreviewId);
        Assert.Equal("index123", result.DocumentId);
        Assert.Equal(1, handler.Posts);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("revision-1", body.RootElement.GetProperty("writeControl").GetProperty("requiredRevisionId").GetString());
        var insert = body.RootElement.GetProperty("requests")[0].GetProperty("insertText");
        Assert.Equal("tab-1", insert.GetProperty("endOfSegmentLocation").GetProperty("tabId").GetString());
        Assert.Equal("\nNew action", insert.GetProperty("text").GetString());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApplyAsync(preview.PreviewId));
        Assert.Equal(1, handler.Posts);
    }

    [Fact]
    public async Task ReplaceIsCaseSensitiveAndRestrictedToFirstTab()
    {
        var (service, handler, _) = MakeService();
        var preview = await service.PreviewAsync("index123", "replace", "old text", "new text");
        await service.ApplyAsync(preview.PreviewId);
        using var body = JsonDocument.Parse(handler.Body!);
        var replace = body.RootElement.GetProperty("requests")[0].GetProperty("replaceAllText");
        Assert.True(replace.GetProperty("containsText").GetProperty("matchCase").GetBoolean());
        Assert.Equal("old text", replace.GetProperty("containsText").GetProperty("text").GetString());
        Assert.Equal("new text", replace.GetProperty("replaceText").GetString());
        Assert.Equal("tab-1", replace.GetProperty("tabsCriteria").GetProperty("tabIds")[0].GetString());
    }

    [Fact]
    public async Task DisabledAndUnapprovedWritesNeverReachProvider()
    {
        var (disabled, disabledHandler, tokenCalls) = MakeService(enabled: false);
        var preview = await disabled.PreviewAsync(null, "append", null, "new text");
        await Assert.ThrowsAsync<InvalidOperationException>(() => disabled.ApplyAsync(preview.PreviewId));
        Assert.Equal(0, disabledHandler.Posts);
        Assert.Equal(0, tokenCalls());
        var (unapproved, handler, _) = MakeService(allowed: false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => unapproved.PreviewAsync(null, "append", null, "new text"));
        Assert.Equal(0, handler.Posts);
    }

    [Fact]
    public async Task RejectedRevisionCannotBeReplayed()
    {
        var (service, handler, _) = MakeService();
        handler.PostStatus = HttpStatusCode.BadRequest;
        var preview = await service.PreviewAsync(null, "append", null, "new text");
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => service.ApplyAsync(preview.PreviewId));
        Assert.Contains("400", error.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApplyAsync(preview.PreviewId));
        Assert.Equal(1, handler.Posts);
    }
}
