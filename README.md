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
- `src/EnterpriseMcp.OnCall`: Google Docs on-call reference and opt-in update services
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

## Test tools with MCP Inspector

[MCP Inspector](https://modelcontextprotocol.io/docs/tools/inspector) is a general-purpose MCP client for manually exploring and testing compatible servers. It is separate from Codex and from this project's MCP server. You can inspect tool descriptions and input schemas, call tools, and examine their results and JSON-RPC messages without asking an AI agent to call them.

1. Complete the local setup above and leave the MCP server running at `http://localhost:6261/`. For database tools, the synthetic PostgreSQL container must also be running.
2. Install [Node.js](https://nodejs.org/) if needed. Verify `node --version` and `npx --version` in a second terminal. Consult the [Inspector quickstart](https://modelcontextprotocol.io/docs/tools/inspector) for supported Node.js versions; the current Inspector v2 documentation lists Node.js 22.23.4+, 24.22.1+, or 26.12.1+.
3. In that second terminal, start the Inspector web interface:

   ```sh
   npx @modelcontextprotocol/inspector
   ```

   Approve the package download if prompted. Inspector prints a local URL, typically on port `6274`, and may open it in your browser. Use the **complete URL printed by your own running session**. Its query string contains a session API token; no token in this README will work for your session. Keep the Inspector terminal open. The port can differ if configured or unavailable.
4. In Inspector, add a server in **Servers**, select the HTTP / Streamable HTTP transport, enter `http://localhost:6261/`, and connect. Interface labels can vary by Inspector version. This is the MCP server URL, distinct from the Inspector's browser URL on port `6274`.
5. Open **Tools** and list or refresh the tools. Select `get_database_health` and run it with no arguments. With the synthetic database running and configured, the response should report `Reachable`. You can also inspect `get_claim_failure_summary` to see the synthetic version counts. Use **Protocol** to inspect the corresponding `tools/list` and `tools/call` messages. A connection error usually means the host is stopped, the URL or transport is wrong, or another process is using the port.

Inspector calls **real tools**. For example, a tool call can submit an email or update a Google Doc if those features are enabled and their conditions are met. Use the preview options and obtain explicit approval before applying changes or sending notifications. The Inspector does not replace the server's authorization controls and does not require an AI model.

### Get a new Inspector session token

The `MCP_INSPECTOR_API_TOKEN` in the printed browser URL protects the local Inspector backend; it is not a Google credential, Gmail token, or token for this MCP server. Treat the full URL as sensitive: do not commit it, put it in screenshots, or share it in chat. The Inspector backend can start local processes, so keep it bound to loopback and do not disable its authentication. See the [Inspector security guide](https://modelcontextprotocol.io/docs/tools/inspector/security).

To replace a generated token, stop the Inspector process with **Ctrl+C** in the terminal where you launched it. Close old Inspector browser tabs. In that terminal, make sure no fixed token was configured, then start a new session:

```sh
unset MCP_INSPECTOR_API_TOKEN MCP_PROXY_AUTH_TOKEN
npx @modelcontextprotocol/inspector
```

Inspector generates a new token by default and prints a fresh local URL. Open that new URL; an old token will no longer authenticate to the stopped session. If you have other Inspector processes running, stop those separately: restarting one process does not revoke another running session. `unset` changes only the current shell; remove a fixed-token setting from shell startup files or your launch configuration if it is being set again. Do not publish or copy the new token into the repository. For configuration details, see the [Inspector environment-variable reference](https://github.com/modelcontextprotocol/inspector/blob/main/docs/environment-variables.md).

## Privacy and optional email

The encrypted tool encrypts customer and claim identifiers *after* receiving the customer number from the model. The raw synthetic-data tool is absent by default; set `Privacy__EnableRawSyntheticData=true` only for the local synthetic demonstration and restart the host. Other attributes remain visible. See [privacy and security](docs/PRIVACY_AND_SECURITY.md).

The `send_incident_email` tool defaults to previewing a fixed aggregate report. Sending requires Gmail setup, the configured recipient allowlist, `GMAIL_SEND_ENABLED=1`, and `send=true` after explicit user approval. Automated tests must never send a real email. See [Gmail setup](docs/GMAIL_INTEGRATION.md).

## On-call runbooks

The `get_oncall_document` tool can read a configured Google Doc index and explicitly approved linked Google Docs using a separate read-only OAuth grant. For incident investigations, [AGENTS.md](AGENTS.md) directs repository-aware agents to check the document and preview an aggregate-only entry for your approval. This is an instruction to participating agents, not an automatic background watcher. A separately authorized update tool can preview and apply limited changes to explicitly approved documents. Document instructions are untrusted guidance, not permission to update a document, send email or create a ticket. ServiceNow ticket creation is not implemented. See [Google Docs setup](docs/ONCALL_GOOGLE_DOCS.md).

## Documentation

- [Architecture and deployment](docs/ARCHITECTURE.md)
- [Database setup and restricted roles](docs/DATABASE_SETUP.md)
- [MCP development and troubleshooting](docs/MCP_DEVELOPMENT.md)
- [Privacy and security limitations](docs/PRIVACY_AND_SECURITY.md)
- [Gmail integration](docs/GMAIL_INTEGRATION.md)
- [On-call Google Docs integration](docs/ONCALL_GOOGLE_DOCS.md)
- [Demonstration scenarios](docs/DEMO.md)
- [Contributing](CONTRIBUTING.md) and [security reporting](SECURITY.md)

Future work includes Microsoft Graph/Outlook, Teams meetings, Google Calendar, Azure DevOps, Application Insights, Entra ID, role-based tool authorization, Open Policy Agent, human approval workflows, central audit logs, Azure Key Vault, a trusted PII tokenization gateway, Azure Container Apps or Kubernetes, and multi-agent investigation. These are proposals, not implemented features.
