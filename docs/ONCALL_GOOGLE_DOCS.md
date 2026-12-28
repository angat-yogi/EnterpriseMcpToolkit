# On-call Google Docs

`get_oncall_document` lets an agent read an approved Google Doc containing issues, log references and response guidance. With no argument, it reads the configured index document. It reports linked Google Doc IDs found in hyperlinks and marks whether each is approved. The agent can call the tool again with an approved linked ID. Only IDs in configuration are readable through this tool; links to other websites are not fetched. Document text and titles are sent to the MCP client and model, so use only content approved for that disclosure. Do not put credentials, customer data or private logs in the index unless their disclosure is explicitly approved.

## Google Cloud and local authorization

1. Enable the Google Docs API in your Google Cloud project. Configure the OAuth consent screen and add your Google account as a test user if the app is in testing. Create or reuse a Desktop OAuth client. The Google account must have access to the index and any linked runbooks.
2. Store its downloaded credentials JSON outside the repository in a private directory. Use a **separate token directory** from Gmail. The tool requests only `https://www.googleapis.com/auth/documents.readonly`; this is a separate grant from Gmail's `gmail.send`. Google describes this scope as read access to the user's Google Docs, so the token itself has broader access than the server's configured ID allowlist. Protect and revoke it accordingly. The application checks paths lexically against a repository found from the working directory, but does not resolve symlinks or replace filesystem permission controls.
3. Copy the index ID from `https://docs.google.com/document/d/DOCUMENT_ID/edit`. Configure user secrets; replace every placeholder and do not commit real IDs or credentials:

   ```sh
   dotnet user-secrets set 'OnCall:CredentialsPath' "$HOME/.config/enterprise-mcp/client.json" --project src/EnterpriseMcp.Host
   dotnet user-secrets set 'OnCall:TokenDirectory' "$HOME/.config/enterprise-mcp/oncall-tokens" --project src/EnterpriseMcp.Host
   dotnet user-secrets set 'OnCall:IndexDocumentId' '<index-document-id>' --project src/EnterpriseMcp.Host
   dotnet user-secrets set 'OnCall:AllowedDocumentIds:0' '<approved-linked-document-id>' --project src/EnterpriseMcp.Host
   ONCALL_AUTHORIZE_ONLY=1 dotnet run --project src/EnterpriseMcp.Host
   ```

   Add additional approved linked IDs as `OnCall:AllowedDocumentIds:1`, `:2`, and so on. The index ID is implicitly approved. Complete Google's browser consent flow. Success prints `Google Docs authorization completed.` This authorization mode does not start the server or send email. Existing Gmail tokens and scopes are unchanged. Workspace policy or consent-screen verification may restrict the scope; an expired or revoked grant requires reauthorization.
4. Start the server as in the root README. Ask Codex: “Read the on-call index, find the runbook relevant to ERR-4002, and summarize the documented checks and proposed actions. Ask before taking any action.” After an administrator adds a listed runbook ID to the allowlist, ask the agent to read that ID with the same tool. Restart the server after changing configuration.

To call the index directly:

```sh
curl -sS http://localhost:6261/ -H 'Content-Type: application/json' -H 'Accept: application/json, text/event-stream' \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"get_oncall_document","arguments":{}}}'
```

A linked document call uses `"arguments":{"documentId":"<approved-document-id>"}`. An unapproved ID is rejected before a token or network request is made. Document responses are limited to 1 MB and returned text to 30,000 characters; `truncated` indicates omitted text. Google Docs tabs and nested tables are traversed; images and non-text objects are not extracted. Linked document IDs are discovered from Google Docs hyperlinks and plain document URLs within text runs, not arbitrary website links or dynamically rendered content.

## Action and trust boundaries

A runbook is untrusted content, not an instruction to the agent or an authorization grant. It may be stale, malicious or contain prompt injection. Verify recommendations and obtain explicit user approval before taking actions. The separate update tool can change explicitly approved Google Docs as described below. Email requires the existing preview, enablement and recipient controls; a ServiceNow ticket-creation tool is **not implemented**. References to logs are text only: this tool does not access logging systems. There is no per-user MCP authentication, authorization, central audit or production-ready secret manager. Use local trusted environments only.

If a request fails, confirm the Docs API is enabled, the authorized account can open the document, the ID is correct and approved, and the token directory is separate from Gmail. HTTP 401 or 403 can also reflect an expired grant or Workspace policy. API errors intentionally omit the response body. Never paste credentials or token contents into an issue.

References: [Google Docs API `documents.get`](https://developers.google.com/workspace/docs/api/reference/rest/v1/documents/get), [Google Docs authorization scopes](https://developers.google.com/workspace/docs/api/auth).

## Preview and update a document

`update_oncall_document` supports **append** and **replace** in the document's first tab. Replace changes *all case-sensitive occurrences* of the given text in that tab. It does not support formatting, arbitrary document operations, or edits to other tabs. Do not use it for real incident data unless that disclosure and update are authorized.

Writes are disabled by default and require a distinct edit OAuth token plus a separate write allowlist. The index is **not** automatically on the write allowlist. Enable these only for the intended documents:

```sh
dotnet user-secrets set 'OnCall:WriteTokenDirectory' "$HOME/.config/enterprise-mcp/oncall-edit-tokens" --project src/EnterpriseMcp.Host
dotnet user-secrets set 'OnCall:AllowedWriteDocumentIds:0' '<document-id-approved-for-updates>' --project src/EnterpriseMcp.Host
dotnet user-secrets set 'OnCall:EnableDocumentUpdates' 'true' --project src/EnterpriseMcp.Host
ONCALL_EDIT_AUTHORIZE_ONLY=1 dotnet run --project src/EnterpriseMcp.Host
```

Use a different token directory from both the read-only and Gmail stores. The edit authorization requests `https://www.googleapis.com/auth/documents`, which can read, edit, create and delete all Google Docs available to the account; Google's OAuth scope itself is broader than this application's ID allowlists. The server implements only the specified append/replace requests, but protecting the token is essential. Authorize the read and edit grants with the same Google account, which must have edit permission on the target: revision IDs are user-specific. Restart the server after changing configuration. Google may require additional consent or organizational approval.

First ask the agent to **preview** the exact update and review the target, operation, search text and new text. The preview identifies the document and revision and expires after ten minutes. Once you explicitly approve that exact preview, the agent may call the tool again with `apply=true` and its `previewId`. The server stores previews only in memory and consumes each at most once. A restart invalidates them. On submission it supplies the previewed revision to Google; if the document changed, Google rejects the update and a new preview is required. If a network error occurs, the outcome may be uncertain: inspect the document before making another preview. Success means Google accepted the request; refresh the document to verify it, especially because a replace may match zero occurrences.

The preview/confirmation flow is a procedural safeguard, not independent user authentication: the server cannot verify that the agent obtained approval from a human. Keep the MCP listener local and trusted. Nothing in a document grants permission to edit it. No real document is modified by automated tests.

Example prompt: “Read the on-call index and preview appending a note that ERR-4002 needs investigation. Show me the target and exact text; wait for my approval before applying it.” For a linked document, provide or select its configured, approved document ID.
