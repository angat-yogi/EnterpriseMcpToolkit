using System.Text.Json;
using System.Text.RegularExpressions;
using Npgsql;

namespace EnterpriseMcp.Host.Security;

// This records transport completion, not proof that a tool succeeded.
public sealed class SharedAuditMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ISharedAuditStore audit)
    {
        if (!context.User.Identity?.IsAuthenticated ?? true)
        {
            await next(context);
            return;
        }
        var subject = context.User.FindFirst("sub")?.Value;
        var issuer = context.User.FindFirst("iss")?.Value;
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(issuer))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        string method = "http", tool = "";
        if (HttpMethods.IsPost(context.Request.Method))
        {
            context.Request.EnableBuffering(bufferThreshold: 30_000, bufferLimit: 1_048_576);
            try
            {
                using var json = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
                if (json.RootElement.ValueKind != JsonValueKind.Object)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }
                if (json.RootElement.TryGetProperty("method", out var m) && m.ValueKind == JsonValueKind.String)
                    method = SafeName(m.GetString());
                if (method == "tools/call" && json.RootElement.TryGetProperty("params", out var p) && p.ValueKind == JsonValueKind.Object &&
                    p.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                    tool = SafeName(n.GetString());
            }
            catch (Exception e) when (e is JsonException or IOException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            finally { context.Request.Body.Position = 0; }
        }
        var id = Guid.NewGuid();
        await audit.StartAsync(id, issuer, subject, method, tool, context.RequestAborted);
        var status = 500;
        try
        {
            if (method == "tools/call" && !SharedToolPolicy.IsAllowed(context.User, tool))
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
            else
                await next(context);
            status = context.Response.StatusCode;
        }
        finally { await audit.CompleteAsync(id, status, CancellationToken.None); }
    }

    private static string SafeName(string? value) => value is not null && Regex.IsMatch(value, "^[A-Za-z0-9_./-]{1,128}$") ? value : "unknown";
}

public interface ISharedAuditStore
{
    Task StartAsync(Guid id, string issuer, string subject, string method, string tool, CancellationToken cancellationToken);
    Task CompleteAsync(Guid id, int status, CancellationToken cancellationToken);
}

public sealed class SharedAuditStore(string connectionString) : ISharedAuditStore
{
    public async Task StartAsync(Guid id, string issuer, string subject, string method, string tool, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("INSERT INTO mcp_audit (id, issuer, subject, method, tool) VALUES (@id, @issuer, @subject, @method, @tool)", connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("issuer", issuer);
        command.Parameters.AddWithValue("subject", subject);
        command.Parameters.AddWithValue("method", method);
        command.Parameters.AddWithValue("tool", tool);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task CompleteAsync(Guid id, int status, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("UPDATE mcp_audit SET completed_at = now(), http_status = @status WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("status", status);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
