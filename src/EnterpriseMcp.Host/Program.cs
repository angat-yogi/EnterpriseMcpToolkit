
using EnterpriseMcp.Database.Services;
using EnterpriseMcp.Host.Tools;
using Npgsql;
using EnterpriseMcp.Privacy.Services;
using EnterpriseMcp.Email.Interfaces;
using EnterpriseMcp.Email.Services;
using EnterpriseMcp.OnCall;
using EnterpriseMcp.Host.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;

var builder = WebApplication.CreateBuilder(args);
var sharedMode = builder.Configuration.GetValue<bool>("SharedAccess:Enabled");
bool IsAllowedEndpoint(Uri uri) => uri.Scheme == Uri.UriSchemeHttps ||
    (builder.Environment.IsDevelopment() && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
if (sharedMode)
{
    var authority = builder.Configuration["SharedAccess:Authority"];
    var audience = builder.Configuration["SharedAccess:Audience"];
    var resource = builder.Configuration["SharedAccess:ResourceUrl"];
    var auditConnection = builder.Configuration.GetConnectionString("AuditDb");
    if (!Uri.TryCreate(authority, UriKind.Absolute, out var issuer) || !IsAllowedEndpoint(issuer) ||
        !Uri.TryCreate(resource, UriKind.Absolute, out var resourceUri) || !IsAllowedEndpoint(resourceUri) || resourceUri.AbsolutePath != "/" || !string.IsNullOrEmpty(resourceUri.Query) || !string.IsNullOrEmpty(resourceUri.Fragment) ||
        string.IsNullOrWhiteSpace(audience) || string.IsNullOrWhiteSpace(auditConnection))
        throw new InvalidOperationException("Shared access requires secure authority and root resource URLs, audience, and AuditDb connection. HTTP is allowed only on loopback in Development.");
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
    {
        options.Authority = authority;
        options.Audience = audience;
        options.RequireHttpsMetadata = issuer.Scheme == Uri.UriSchemeHttps;
        options.MapInboundClaims = false;
        options.TokenValidationParameters.ValidateIssuer = true;
        options.TokenValidationParameters.ValidateAudience = true;
        options.TokenValidationParameters.ValidateLifetime = true;
        options.TokenValidationParameters.ValidAlgorithms = ["RS256"];
        options.Events = new JwtBearerEvents
        {
            OnChallenge = context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.WWWAuthenticate = $"Bearer resource_metadata=\"{resource!.TrimEnd('/')}/.well-known/oauth-protected-resource\"";
                return Task.CompletedTask;
            }
        };
    });
    builder.Services.AddAuthorization();
    builder.Services.AddSingleton<ISharedAuditStore>(new SharedAuditStore(auditConnection));
}


GmailAuthenticationService CreateGmailAuth() => new(
    builder.Configuration["Gmail:CredentialsPath"] ?? "/nonexistent/gmail-credentials.json",
    builder.Configuration["Gmail:TokenDirectory"] ?? Path.Combine(Path.GetTempPath(), "enterprise-mcp-unconfigured-token-store"));

GoogleDocsAuthentication CreateDocsAuth() => new(
    builder.Configuration["OnCall:CredentialsPath"] ?? throw new InvalidOperationException("Missing OnCall credentials path"),
    builder.Configuration["OnCall:TokenDirectory"] ?? throw new InvalidOperationException("Missing OnCall token directory"));

GoogleDocsAuthentication CreateDocsEditAuth() => new(
    builder.Configuration["OnCall:CredentialsPath"] ?? throw new InvalidOperationException("Missing OnCall credentials path"),
    builder.Configuration["OnCall:WriteTokenDirectory"] ?? throw new InvalidOperationException("Missing OnCall write token directory"),
    allowEdits: true);

if (Environment.GetEnvironmentVariable("ONCALL_EDIT_AUTHORIZE_ONLY") == "1")
{
    await CreateDocsEditAuth().AuthorizeAsync();
    Console.WriteLine("Google Docs edit authorization completed.");
    return;
}

if (Environment.GetEnvironmentVariable("ONCALL_AUTHORIZE_ONLY") == "1")
{
    await CreateDocsAuth().AuthorizeAsync();
    Console.WriteLine("Google Docs authorization completed.");
    return;
}

if (Environment.GetEnvironmentVariable("GMAIL_AUTHORIZE_ONLY") == "1")
{
    await CreateGmailAuth().AuthorizeAsync();
    Console.WriteLine("Gmail authorization completed.");
    return;
}

builder.Services.AddSingleton(_ => CreateGmailAuth());
builder.Services.AddSingleton<IEmailService>(sp => new GuardedEmailService(new GmailEmailService(
    sp.GetRequiredService<GmailAuthenticationService>(),
    builder.Configuration["Gmail:Sender"] ?? "",
    builder.Configuration["Gmail:AllowedRecipient"] ?? "",
    Environment.GetEnvironmentVariable("GMAIL_SEND_ENABLED") == "1"),
    builder.Configuration["Gmail:AllowedRecipient"] ?? "",
    Environment.GetEnvironmentVariable("GMAIL_SEND_ENABLED") == "1"));


var encryptionKey =
    builder.Configuration["Privacy:EncryptionKey"]
    ?? throw new InvalidOperationException(
        "Privacy encryption key is missing.");

builder.Services.AddSingleton(
    new AesEncryptionService(encryptionKey));

// Retrieve the database connection string.
var connectionString =
    builder.Configuration.GetConnectionString("InsuranceDb")
    ?? throw new InvalidOperationException(
        "InsuranceDb connection string is missing.");

// Register the PostgreSQL data source.
builder.Services.AddSingleton<NpgsqlDataSource>(_ =>
    NpgsqlDataSource.Create(connectionString));

// Register our database service.
builder.Services.AddScoped<ClaimInvestigationService>();

// Use a separate read-only OAuth grant and a fixed Google Docs endpoint.
builder.Services.AddSingleton(_ => CreateDocsAuth());
builder.Services.AddSingleton(sp => new OnCallDocumentService(
    new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) },
    cancellationToken => sp.GetRequiredService<GoogleDocsAuthentication>().GetAccessTokenAsync(cancellationToken),
    builder.Configuration["OnCall:IndexDocumentId"] ?? "",
    builder.Configuration.GetSection("OnCall:AllowedDocumentIds").GetChildren().Select(x => x.Value ?? "")));

builder.Services.AddSingleton(sp => new OnCallDocumentUpdateService(
    sp.GetRequiredService<OnCallDocumentService>(),
    new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) },
    async cancellationToken => await CreateDocsEditAuth().GetAccessTokenAsync(cancellationToken),
    builder.Configuration.GetValue<bool>("OnCall:EnableDocumentUpdates"),
    builder.Configuration.GetSection("OnCall:AllowedWriteDocumentIds").GetChildren().Select(x => x.Value ?? "")));

// Register MCP capabilities.
var mcp = builder.Services
    .AddMcpServer()
    .WithHttpTransport(options =>
    {
        options.Stateless = true;
    })
    .WithTools<RandomNumberTools>();

if (sharedMode)
    mcp.WithTools<GroupAccessDemoTools>();

// Shared mode must never fall back to the server's shared downstream credentials.
// Re-enable each tool only after its downstream per-user authorization is implemented.
if (!sharedMode)
{
    mcp.WithTools<ClaimInvestigationTools>()
        .WithTools<CustomerPrivacyTools>()
        .WithTools<OnCallTools>()
        .WithTools<EmailTools>()
        .WithTools<OnCallUpdateTools>();
    if (builder.Configuration.GetValue<bool>("Privacy:EnableRawSyntheticData"))
        mcp.WithTools<RawCustomerPrivacyTools>();
}

var privacyConnectionString =
    builder.Configuration.GetConnectionString("PrivacyDb")
    ?? throw new InvalidOperationException(
        "PrivacyDb connection string is missing.");

builder.Services.AddKeyedSingleton<NpgsqlDataSource>(
    "PrivacyDb",
    (_, _) => NpgsqlDataSource.Create(
        privacyConnectionString));

builder.Services.AddScoped<CustomerClaimService>(sp =>
    new CustomerClaimService(
        sp.GetRequiredKeyedService<NpgsqlDataSource>(
            "PrivacyDb")));

var app = builder.Build();

if (sharedMode)
{
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseMiddleware<SharedAuditMiddleware>();
    app.MapGet("/.well-known/oauth-protected-resource", () => Results.Json(new
    {
        resource = builder.Configuration["SharedAccess:ResourceUrl"]!.TrimEnd('/') + "/",
        authorization_servers = new[] { builder.Configuration["SharedAccess:Authority"]!.TrimEnd('/') }
    })).AllowAnonymous();
    app.MapMcp().RequireAuthorization();
}
else app.MapMcp();

app.Run();
