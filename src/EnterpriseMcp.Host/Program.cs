
using EnterpriseMcp.Database.Services;
using EnterpriseMcp.Host.Tools;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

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
builder.Services
    .AddMcpServer()
    .WithHttpTransport(options =>
    {
        options.Stateless = true;
    })
    .WithTools<RandomNumberTools>()
    .WithTools<ClaimInvestigationTools>();

var app = builder.Build();

app.MapMcp();

app.Run();
