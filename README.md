# Enterprise MCP Toolkit
[![M8ven Score](https://m8ven.ai/badge/mcp/angat-yogi-enterprisemcptoolkit-q9kf2e?v=c9e8192495adcd1c08727d370fd1f6fe)](https://m8ven.ai/mcp/angat-yogi-enterprisemcptoolkit-q9kf2e?s=readme)

A local, synthetic insurance-claims lab demonstrating an ASP.NET Core Model Context Protocol (MCP) server, PostgreSQL access boundaries, identifier encryption and optional Gmail incident reports. It is educational software, not a production-ready or HIPAA-compliant system.

## Why this exists

An operations team needs to understand a deployment regression without giving an AI agent database credentials or customer tables. This server offers fixed, aggregate queries through MCP. The seeded scenario contains 1,000 synthetic claims: version 2.4.0 has 500 claims and no failures; 2.4.1 has 500 claims and 125 failures (25%), associated with missing secondary diagnosis and `ERR-4002`. Association does not prove root cause.

## MCP concepts

MCP is a protocol for exposing capabilities and context to AI applications. An **MCP server** hosts tools; an **MCP client** connects to it and invokes them; a **tool** is a named operation with an input schema; an **AI agent** decides which tools to use in pursuit of a user request. A traditional REST API exposes application-specific endpoints; MCP standardizes discovery and invocation using JSON-RPC. This project implements stateless streamable HTTP locally. The default lab is unauthenticated; an experimental, authenticated local setup is described below. Neither is ready for a shared deployment.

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

## Experimental local Google sign-in and auditing

This separate local test uses Google sign-in through Keycloak to associate MCP requests with a signed-in subject. It is **not a shared or production deployment**. Two Google users have each signed in and invoked a health-check tool locally; the two calls were recorded under distinct subjects. The Keycloak configuration and audit database were provisioned manually for this test; the Compose file alone does not recreate the Google identity provider, OAuth client, or audit role and database on a fresh installation.

### The changes in plain language

- **A sign-in desk:** A separate Keycloak service on this computer asks Google to confirm who is signing in. It has its own database and does not change the other Keycloak installations on this computer.
- **An ID check:** In the experimental mode, the MCP server checks the sign-in credential that Codex brings before allowing a tool request. The ordinary lab on port `6261` remains a separate, unauthenticated setup.
- **A record book:** The server records which authenticated Keycloak subject requested a tool and when. An administrator can look up the subject in Keycloak to identify the person. The record does not contain the user's prompt or the tool's arguments.
- **Two-person test:** Two people previously signed in separately and called the database health tool. The local audit records contained two different subject identifiers. The health tool is now disabled in authenticated mode until it can use each person's database access.
- **Downstream access held back:** Authenticated mode exposes only the random-number tool and two no-data group-access demonstrations. Database, document, and email tools are disabled until they can use the requesting person's own downstream permissions. The default local demo still offers its existing tools with shared credentials.
- **Example directory groups:** The local Keycloak realm has `claims-readers`, `oncall-readers`, and `privacy-readers` groups. The local MCP policy uses those groups to restrict the demonstration tools; group membership does not grant database or document access.

### What happens after a prompt

1. A person asks Codex a question. Codex decides whether to call an MCP tool; a prompt that does not result in an MCP call produces no MCP audit record.
2. If the local test connection needs authentication, Codex discovers the MCP server's authorization metadata and starts OAuth authorization with Keycloak. Keycloak redirects the person to Google, and Google returns the sign-in result to Keycloak. The local test callback is `http://localhost:8180/realms/enterprise-mcp/broker/google/endpoint`.
3. Keycloak issues Codex an access token. Codex sends it with MCP requests. The host checks the signature, issuer, audience and expiry, then uses the token's issuer and subject claims as the request identity. It does not take the identity from the prompt.
4. Before dispatching an authenticated request, the host inserts an audit record in PostgreSQL. If that insert fails, the request is not dispatched. The record contains a generated ID, timestamps, issuer, subject, protocol method, tool name when present, and HTTP status. The subject is a stable Keycloak identifier; an authorized administrator must use Keycloak to associate it with a person. It does not store the prompt, tool arguments, report contents, or tokens.
5. The tool runs and Codex uses its result to answer the person. The audit completion status is the HTTP transport status: HTTP 200 does **not** necessarily mean the tool or JSON-RPC operation succeeded. If the process stops before completion is recorded, an entry can remain incomplete.

Each HTTP request has its own generated audit ID. The server does not receive a trusted ID for the original prompt and cannot reliably group its tool calls into a conversation. Rejected unauthenticated requests and malformed requests are not included in this audit table. Audit storage is a local development database, not a tamper-resistant central audit service.

In authenticated mode the host omits all tools that use a database or Google service: per-user downstream authorization is not implemented. Email and document updates also require user-bound approval. In the default unauthenticated lab, Google Docs read access uses separately configured shared Google credentials; the Google account used for sign-in is not automatically the account that accesses Docs.

There is a prototype per-request Google token provider with mocked tests for separate users and a Google 403 response. It is not registered with the host and has not been tested against a real Google document. Per-user consent, secure token handling, and live allow/deny verification must be completed before the document tool is enabled in authenticated mode.

The demonstration policy permits `get_claims_access_demo` to `/claims-readers`, `get_oncall_access_demo` to `/oncall-readers`, and `get_random_number` to members of any of the three configured groups. Unknown tools and calls without a matching group are denied and recorded with HTTP 403. The two access-demo tools return only a fixed message; they do not access downstream systems. Group claims are checked from the validated access token, so changes in group membership may not take effect until a new token is issued. Token lifetime and revocation handling need further work for shared deployment.

The two-user local test verified both directions: user 1's claims demo was allowed and on-call demo denied; user 2's claims demo was denied and on-call demo allowed. All four results appeared in the audit table. This tests the MCP-layer group policy only, not PostgreSQL or Google Docs authorization.

### Restart the existing local test

These commands assume the local instance was already provisioned, including `.env.keycloak-local`, the Google provider, `enterprise-mcp-codex` client, and audit database. The ignored environment file contains local secrets; keep it private and do not commit or share it. Restart the synthetic database as described above, then start the identity services:

```sh
docker compose -p enterprise-mcp-identity --env-file .env.keycloak-local -f docker-compose.keycloak.yml up -d
```

The identity service uses `http://localhost:8180`; its database is bound to loopback port `5544`. To start the authenticated host on `http://localhost:6262`, use the existing .NET user secrets for the synthetic databases and run:

```sh
python3 - <<'PY'
import os, pathlib
values = dict(line.split('=', 1) for line in pathlib.Path('.env.keycloak-local').read_text().splitlines() if '=' in line)
env = os.environ.copy()
env.update({
    'ASPNETCORE_ENVIRONMENT': 'Development',
    'ASPNETCORE_URLS': 'http://localhost:6262',
    'SharedAccess__Enabled': 'true',
    'SharedAccess__Authority': 'http://localhost:8180/realms/enterprise-mcp',
    'SharedAccess__Audience': 'enterprise-mcp',
    'SharedAccess__ResourceUrl': 'http://localhost:6262/',
    'ConnectionStrings__AuditDb': 'Host=localhost;Port=5544;Database=mcp_audit;Username=mcp_audit_writer;Password=' + values['KEYCLOAK_AUDIT_PASSWORD'],
})
os.execvpe('dotnet', ['dotnet', 'run', '--no-launch-profile', '--project', 'src/EnterpriseMcp.Host'], env)
PY
```

The local Codex connections are named `enterprise-local-test` and `enterprise-local-user2`. If a connection needs authorization again, run `codex mcp login <connection-name>` and complete Google sign-in in the browser. The earlier health calls returned `Reachable` and produced audit entries with distinct subjects, but that tool is no longer exposed in authenticated mode while per-user database access is developed. For a Google app in External testing mode, each Google account must be listed as a test user. A private browser window can prevent accidentally reusing another user's Google or Keycloak session.

If the active Codex approval policy requires a human to approve tool calls, run `codex` interactively and approve the request when prompted. A non-interactive `codex exec` run cannot display that approval prompt and may cancel the call before it reaches the MCP server.

Do not expose these development services to a network. A shared deployment still needs a publicly reachable HTTPS identity service, secure OAuth client registration and authorization policies, durable protected audit storage, user-bound approval for writes, and full two-user and failure-path testing. Google Cloud and the local Keycloak client have separate OAuth configurations; changing the local URL requires a matching Google redirect URI.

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
