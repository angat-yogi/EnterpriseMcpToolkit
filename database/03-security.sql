\getenv reader_password MCP_READER_PASSWORD
\getenv privacy_password MCP_PRIVACY_PASSWORD
CREATE ROLE mcp_reader LOGIN PASSWORD :'reader_password';
CREATE ROLE mcp_privacy LOGIN PASSWORD :'privacy_password';
REVOKE ALL ON SCHEMA public FROM PUBLIC;
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM PUBLIC;
CREATE SCHEMA ai_safe;
CREATE SCHEMA internal;
CREATE VIEW ai_safe.claim_failure_summary AS
 SELECT l.app_version, count(*) AS total_claims,
 count(*) FILTER (WHERE c.status = 'Failed') AS failed_claims,
 round(100.0 * count(*) FILTER (WHERE c.status = 'Failed') / NULLIF(count(*), 0), 2) AS failure_rate
 FROM public.claims c JOIN public.claim_processing_logs l USING (claim_id) GROUP BY l.app_version;
CREATE VIEW ai_safe.claim_failure_patterns AS
 SELECT l.app_version, (c.secondary_diagnosis IS NULL) AS missing_secondary_diagnosis,
 count(*) AS total_claims, count(*) FILTER (WHERE c.status = 'Failed') AS failed_claims
 FROM public.claims c JOIN public.claim_processing_logs l USING (claim_id)
 GROUP BY l.app_version, (c.secondary_diagnosis IS NULL);
CREATE VIEW ai_safe.error_summary AS
 SELECT app_version, error_code, count(*) AS occurrences FROM public.claim_processing_logs
 WHERE error_code IS NOT NULL GROUP BY app_version, error_code;
CREATE VIEW internal.customer_claim_details AS
 SELECT c.customer_id AS customer_number, c.claim_id, c.status,
 (c.secondary_diagnosis IS NULL) AS missing_secondary_diagnosis, l.error_code, l.app_version
 FROM public.claims c JOIN public.claim_processing_logs l USING (claim_id);
GRANT USAGE ON SCHEMA ai_safe TO mcp_reader;
GRANT SELECT ON ALL TABLES IN SCHEMA ai_safe TO mcp_reader;
GRANT USAGE ON SCHEMA internal TO mcp_privacy;
GRANT SELECT ON internal.customer_claim_details TO mcp_privacy;
