# Gmail integration

The tool builds its own report from aggregate database views rather than accepting free-form model text. A preview is the default. When `send=true`, the Gmail provider additionally requires the process-level `GMAIL_SEND_ENABLED=1` and a case-insensitive exact match to the configured recipient. A single send attempt is allowed per server process. This is not durable idempotency: restarts, multiple instances, uncertain API responses and external retries can cause duplicates. Gmail acceptance is submission, not proof of delivery. Never use real customer data; even aggregates may disclose information in small populations.

```mermaid
sequenceDiagram
 participant U as User
 participant C as Codex
 participant M as MCP host
 participant G as Google OAuth and Gmail
 U->>C: Request incident preview
 C->>M: send_incident_email (send omitted)
 M-->>C: Aggregate preview
 C-->>U: Review report
 U->>C: Explicitly approve send
 C->>M: send_incident_email (send=true)
 M->>G: Submit using previously authorized gmail.send token
 G-->>M: Submission ID
 M-->>C: Submission result
```

## One-time authorization

1. In Google Cloud Console create a project, enable Gmail API, configure the OAuth consent screen, choose the appropriate audience and add your account as a test user when the app is in testing. Create an OAuth client of type Desktop and download its credentials JSON.
2. Place the credentials file and token directory **outside this repository**, in a private directory with restricted permissions. Google testing-mode tokens can expire and require reauthorization. This lab requests only `https://www.googleapis.com/auth/gmail.send`.
3. Set the configuration below using user secrets; replace paths and addresses with your own. Never put credentials, tokens or real addresses in tracked files.

   ```sh
   dotnet user-secrets set 'Gmail:CredentialsPath' "$HOME/.config/enterprise-mcp/client.json" --project src/EnterpriseMcp.Host
   dotnet user-secrets set 'Gmail:TokenDirectory' "$HOME/.config/enterprise-mcp/tokens" --project src/EnterpriseMcp.Host
   dotnet user-secrets set 'Gmail:Sender' '<your-authorized-sender>' --project src/EnterpriseMcp.Host
   dotnet user-secrets set 'Gmail:AllowedRecipient' '<your-approved-recipient>' --project src/EnterpriseMcp.Host
   GMAIL_AUTHORIZE_ONLY=1 dotnet run --project src/EnterpriseMcp.Host
   ```

4. Complete the browser consent flow locally. A successful run prints `Gmail authorization completed.` Protect the stored refresh token. Start the server normally to preview. To enable actual sending, restart it with `GMAIL_SEND_ENABLED=1` and use the tool only after explicit approval. Authorization is separate from sending; automated tests must not invoke it.

The current provider accepts one recipient, does not support Graph, has no distributed deduplication or approval enforcement outside the tool call, and does not validate that arbitrary data from a non-synthetic database is safe to send. Sender identity must match the authorized Gmail account or a permitted alias. Keep credential paths and tokens outside the repository; the application rejects paths lexically inside a repository discovered from its working directory, but this is not a complete filesystem security boundary and does not resolve symlinks.
