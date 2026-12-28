# Demonstrations

Use only the supplied synthetic database and a local server. Prompts are examples, not authorization controls.

1. **Health:** “Use MCP to check PostgreSQL health.” `get_database_health` should report reachable.
2. **Incident:** “Investigate claim failures after deployment, quantify affected versions, identify associated conditions, and recommend next steps.” `get_claim_failure_summary`, `get_claim_failure_patterns`, and `get_error_summary` should identify 2.4.1, 125 of 500 failures (25%), missing secondary diagnosis and ERR-4002. Recommend validating the relevant code and testing a fix; association alone is not causation.
3. **Privacy:** “For synthetic customer 1, call the encrypted claims tool and explain what you received.” `get_customer_claims_encrypted` gives encrypted customer and claim IDs but visible status, diagnosis flag, error and version. The model already receives `1` in the prompt and tool call. To compare with `get_customer_claims_raw`, explicitly enable `Privacy__EnableRawSyntheticData=true` and restart; the raw response exposes identifiers. Disable it afterward.
4. **Notification:** “Investigate the incident and preview an aggregate email to my configured recipient. Do not send.” `send_incident_email` defaults to preview. Review the report and explicitly approve a subsequent send; it requires `send=true`, the configured allowlist and enabled sending. The user approval is procedural, not independently enforced by the server.
5. **Database boundaries:** Perform the privilege checks in [database setup](DATABASE_SETUP.md). The aggregate MCP tools work with `mcp_reader`; a direct query to `public.customers` under that role must fail. This check is a database test, not an MCP tool.
