# Enterprise MCP Toolkit

A local, synthetic insurance-claims lab demonstrating an ASP.NET Core Model Context Protocol (MCP) server, PostgreSQL access boundaries, identifier encryption and optional Gmail incident reports. It is educational software, not a production-ready or HIPAA-compliant system.

## Why this exists

An operations team needs to understand a deployment regression without giving an AI agent database credentials or customer tables. This server offers fixed, aggregate queries through MCP. The seeded scenario contains 1,000 synthetic claims: version 2.4.0 has 500 claims and no failures; 2.4.1 has 500 claims and 125 failures (25%), associated with missing secondary diagnosis and `ERR-4002`. Association does not prove root cause.

## MCP concepts

MCP is a protocol for exposing capabilities and context to AI applications. An **MCP server** hosts tools; an **MCP client** connects to it and invokes them; a **tool** is a named operation with an input schema; an **AI agent** decides which tools to use in pursuit of a user request. A traditional REST API exposes application-specific endpoints; MCP standardizes discovery and invocation using JSON-RPC. MCP can run locally over HTTP or other transports, or remotely behind appropriate security controls. This project implements stateless streamable HTTP locally; remote authentication is future work.

```mermaid
flowchart LR
 U[User] --> A[Codex agent and MCP client]
 A -->|tool discovery and calls| H[ASP.NET Core MCP host]
 H --> Q[Approved aggregate queries]
 Q -->|restricted reader| V[AI-safe views]
 V --> DB[(Synthetic PostgreSQL)]
 H --> P[Privacy experiment]
 P -->|separate restricted role| DB
 H --> E[Optional Gmail provider]
 E --> G[Gmail API]
```

## Contents and stack

- `src/EnterpriseMcp.Host`: HTTP transport, DI and tools
- `src/EnterpriseMcp.Database`: Npgsql queries and models
- `src/EnterpriseMcp.Privacy`: AES-GCM encryption
- `src/EnterpriseMcp.Email`: email abstraction and Gmail implementation
- `database/`: synthetic schema, seed and restricted roles/views
- `tests/`: automated tests; `docs/`: detailed guides

Requires macOS (or equivalent Unix environment), .NET SDK 10, Docker Desktop with Compose, and optionally Codex CLI and a Google account. Uses PostgreSQL 17, the official MCP C# SDK, Npgsql, Google Gmail API and OAuth 2.0.

## Run the lab on a Mac

1. Install the [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Docker Desktop](https://docs.docker.com/desktop/setup/install/mac-install/). Start Docker Desktop. Verify:

   ```sh
   dotnet --version
   docker version
   docker compose version
   ```

   The SDK should report `10.x`; Docker must show both client and server.

2. Clone your approved repository URL, enter its directory, then create a local environment file:

   ```sh
   git clone <your-repository-url>
   cd EnterpriseMcpToolkit
   cp .env.example .env
   ```

   Edit `.env`, replacing all three placeholders with different locally generated passwords. This file is ignored; never commit it. Compose uses these values only during first initialization.

3. Start the synthetic database and verify configuration:

   ```sh
   docker compose config --quiet
   docker compose up -d
   docker compose ps
   ```

   The PostgreSQL service should become healthy. Initialization creates four tables, inserts synthetic data, and creates restricted views and roles. Existing volumes are not reinitialized; see [database setup](docs/DATABASE_SETUP.md) before using an existing volume.

4. Configure the server with .NET user secrets, replacing placeholders with the passwords from `.env`. These commands store secrets outside the repository. Use only this local synthetic database.

   ```sh
   dotnet user-secrets set 'ConnectionStrings:InsuranceDb' 'Host=localhost;Port=5433;Database=insurance;Username=mcp_reader;Password=<reader-password>' --project src/EnterpriseMcp.Host
   dotnet user-secrets set 'ConnectionStrings:PrivacyDb' 'Host=localhost;Port=5433;Database=insurance;Username=mcp_privacy;Password=<privacy-password>' --project src/EnterpriseMcp.Host
   dotnet user-secrets set 'Privacy:EncryptionKey' "$(openssl rand -base64 32)" --project src/EnterpriseMcp.Host
   dotnet restore
   dotnet build --no-restore
   dotnet test --no-build
   dotnet run --project src/EnterpriseMcp.Host --launch-profile http
   ```

   Keep the generated encryption key: old ciphertext cannot be decrypted without it. The host listens locally at `http://localhost:6261/`. Start a second terminal for client commands. Tool access is unauthenticated: do not expose this listener to untrusted networks.

5. Inspect tools using JSON-RPC over HTTP. Streamable HTTP accepts JSON and event-stream responses:

   ```sh
   curl -sS http://localhost:6261/ -H 'Content-Type: application/json' -H 'Accept: application/json, text/event-stream' \
     -d '{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{}}'
   curl -sS http://localhost:6261/ -H 'Content-Type: application/json' -H 'Accept: application/json, text/event-stream' \
     -d '{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"get_database_health","arguments":{}}}'
   ```

   `tools/list` describes available tools and their schemas; `tools/call` invokes one. The health result should indicate `Reachable` when the configured database is available. JSON-RPC supplies the method, parameters and request ID; it is not itself an authorization system.

6. Add the HTTP server to Codex:

   ```sh
   codex mcp add enterprise-mcp --url http://localhost:6261/
   codex mcp list
   ```

   Ask Codex: “Use the MCP tools to investigate claim failures after deployment. Quantify the affected version, identify associated conditions and recommend next steps.” Expected results are the synthetic figures above. See [demos](docs/DEMO.md).

## Privacy and optional email

The encrypted tool encrypts customer and claim identifiers *after* receiving the customer number from the model. The raw synthetic-data tool is absent by default; set `Privacy__EnableRawSyntheticData=true` only for the local synthetic demonstration and restart the host. Other attributes remain visible. See [privacy and security](docs/PRIVACY_AND_SECURITY.md).

The `send_incident_email` tool defaults to previewing a fixed aggregate report. Sending requires Gmail setup, the configured recipient allowlist, `GMAIL_SEND_ENABLED=1`, and `send=true` after explicit user approval. Automated tests must never send a real email. See [Gmail setup](docs/GMAIL_INTEGRATION.md).

## Documentation

- [Architecture and deployment](docs/ARCHITECTURE.md)
- [Database setup and restricted roles](docs/DATABASE_SETUP.md)
- [MCP development and troubleshooting](docs/MCP_DEVELOPMENT.md)
- [Privacy and security limitations](docs/PRIVACY_AND_SECURITY.md)
- [Gmail integration](docs/GMAIL_INTEGRATION.md)
- [Demonstration scenarios](docs/DEMO.md)
- [Contributing](CONTRIBUTING.md) and [security reporting](SECURITY.md)

Future work includes Microsoft Graph/Outlook, Teams meetings, Google Calendar, Azure DevOps, Application Insights, Entra ID, role-based tool authorization, Open Policy Agent, human approval workflows, central audit logs, Azure Key Vault, a trusted PII tokenization gateway, Azure Container Apps or Kubernetes, and multi-agent investigation. These are proposals, not implemented features.
