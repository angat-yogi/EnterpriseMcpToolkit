
using EnterpriseMcp.Database.Services;
using EnterpriseMcp.Host.Tools;
using Npgsql;
using EnterpriseMcp.Privacy.Services;
using EnterpriseMcp.Email.Interfaces;
using EnterpriseMcp.Email.Services;

var builder = WebApplication.CreateBuilder(args);


GmailAuthenticationService CreateGmailAuth() => new(
    builder.Configuration["Gmail:CredentialsPath"] ?? "/nonexistent/gmail-credentials.json",
    builder.Configuration["Gmail:TokenDirectory"] ?? Path.Combine(Path.GetTempPath(), "enterprise-mcp-unconfigured-token-store"));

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

// Register MCP capabilities.
var mcp = builder.Services
    .AddMcpServer()
    .WithHttpTransport(options =>
    {
        options.Stateless = true;
    })
    .WithTools<RandomNumberTools>()
    .WithTools<ClaimInvestigationTools>()
    .WithTools<CustomerPrivacyTools>()
    .WithTools<EmailTools>();

if (builder.Configuration.GetValue<bool>("Privacy:EnableRawSyntheticData"))
    mcp.WithTools<RawCustomerPrivacyTools>();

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

app.MapMcp();

app.Run();
