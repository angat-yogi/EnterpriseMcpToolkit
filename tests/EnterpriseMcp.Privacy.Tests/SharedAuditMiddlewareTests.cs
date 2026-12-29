using System.Security.Claims;
using System.Text;
using EnterpriseMcp.Host.Security;
using Microsoft.AspNetCore.Http;

namespace EnterpriseMcp.Privacy.Tests;

public class SharedAuditMiddlewareTests
{
    private sealed class Audit : ISharedAuditStore
    {
        public List<(Guid Id, string Issuer, string Subject, string Method, string Tool)> Started { get; } = [];
        public List<(Guid Id, int Status)> Completed { get; } = [];
        public bool FailStart { get; set; }
        public Task StartAsync(Guid id, string issuer, string subject, string method, string tool, CancellationToken cancellationToken)
        {
            if (FailStart) throw new InvalidOperationException("audit unavailable");
            Started.Add((id, issuer, subject, method, tool));
            return Task.CompletedTask;
        }
        public Task CompleteAsync(Guid id, int status, CancellationToken cancellationToken)
        {
            Completed.Add((id, status));
            return Task.CompletedTask;
        }
    }

    private static DefaultHttpContext Request(string subject, string body, string? group = null)
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", "https://issuer.example"), new Claim("sub", subject)], "test"));
        if (group is not null) ((ClaimsIdentity)context.User.Identity!).AddClaim(new Claim("groups", group));
        context.Request.Method = "POST";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return context;
    }

    [Fact]
    public async Task RecordsEachVerifiedSubjectAndToolWithoutArguments()
    {
        var audit = new Audit();
        var middleware = new SharedAuditMiddleware(context => { context.Response.StatusCode = 204; return Task.CompletedTask; });
        const string body = "{\"method\":\"tools/call\",\"params\":{\"name\":\"get_claims_access_demo\",\"arguments\":{\"secret\":\"private-value\"}}}";
        await middleware.InvokeAsync(Request("user-one", body, "/claims-readers"), audit);
        await middleware.InvokeAsync(Request("user-two", body, "/claims-readers"), audit);
        Assert.Equal(new[] { "user-one", "user-two" }, audit.Started.Select(x => x.Subject));
        Assert.All(audit.Started, x => Assert.Equal("get_claims_access_demo", x.Tool));
        Assert.All(audit.Completed, x => Assert.Equal(204, x.Status));
        Assert.Equal(audit.Started.Select(x => x.Id), audit.Completed.Select(x => x.Id));
    }

    [Theory]
    [InlineData("get_claims_access_demo", "/claims-readers", true)]
    [InlineData("get_claims_access_demo", "/oncall-readers", false)]
    [InlineData("get_oncall_access_demo", "/oncall-readers", true)]
    [InlineData("get_oncall_access_demo", "/claims-readers", false)]
    [InlineData("get_random_number", "/privacy-readers", true)]
    [InlineData("get_random_number", null, false)]
    [InlineData("get_database_health", "/claims-readers", false)]
    [InlineData("unknown_tool", "/claims-readers", false)]
    public async Task GroupPolicyEnforcesAndAuditsEachCall(string tool, string? group, bool allowed)
    {
        var called = false;
        var middleware = new SharedAuditMiddleware(_ => { called = true; return Task.CompletedTask; });
        var context = Request("user", $"{{\"method\":\"tools/call\",\"params\":{{\"name\":\"{tool}\"}}}}", group);
        var audit = new Audit();
        await middleware.InvokeAsync(context, audit);
        Assert.Equal(allowed, called);
        Assert.Equal(allowed ? 200 : 403, context.Response.StatusCode);
        Assert.Equal(allowed ? 200 : 403, Assert.Single(audit.Completed).Status);
    }

    [Fact]
    public async Task AuditFailurePreventsDispatch()
    {
        var called = false;
        var middleware = new SharedAuditMiddleware(_ => { called = true; return Task.CompletedTask; });
        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(Request("user", "{\"method\":\"tools/list\"}"), new Audit { FailStart = true }));
        Assert.False(called);
    }

    [Fact]
    public async Task RejectsBatchRequestsBeforeDispatch()
    {
        var called = false;
        var middleware = new SharedAuditMiddleware(_ => { called = true; return Task.CompletedTask; });
        var context = Request("user", "[]");
        var audit = new Audit();
        await middleware.InvokeAsync(context, audit);
        Assert.Equal(400, context.Response.StatusCode);
        Assert.False(called);
        Assert.Empty(audit.Started);
    }

    [Fact]
    public async Task DispatchExceptionIsRecordedAsServerFailure()
    {
        var audit = new Audit();
        var middleware = new SharedAuditMiddleware(_ => throw new InvalidOperationException("failure"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(Request("user", "{\"method\":\"tools/list\"}"), audit));
        Assert.Equal(500, Assert.Single(audit.Completed).Status);
    }
}
