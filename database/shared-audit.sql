-- Run explicitly against the dedicated audit database before enabling shared mode.
CREATE TABLE IF NOT EXISTS mcp_audit (
    id uuid PRIMARY KEY,
    started_at timestamptz NOT NULL DEFAULT now(),
    completed_at timestamptz,
    issuer text NOT NULL,
    subject text NOT NULL,
    method text NOT NULL,
    tool text NOT NULL,
    http_status integer
);
