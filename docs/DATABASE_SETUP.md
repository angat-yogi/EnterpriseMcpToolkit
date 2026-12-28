# Database setup

Docker Compose starts PostgreSQL 17 bound to loopback port 5433. On an empty volume PostgreSQL runs `01-schema.sql`, `02-seed.sql`, and `03-security.sql` in order. The tables are customers, policies, claims and claim_processing_logs. Generated names, addresses and identifiers are synthetic. The last 500 claim logs are version 2.4.1; one quarter of those claims lack secondary diagnosis and fail.

The initialization script creates `ai_safe` aggregate views and `internal.customer_claim_details`. `mcp_reader` can query only the aggregate views, and `mcp_privacy` only the limited detail view. Neither has direct public-table access. Views are owned by the initializing administrator and intentionally operate with owner privileges. Verify boundaries after starting a fresh instance:

```sh
docker compose exec postgres psql -U lab_admin -d insurance -c "SELECT has_table_privilege('mcp_reader', 'public.customers', 'SELECT') AS reader_customers, has_table_privilege('mcp_privacy', 'public.customers', 'SELECT') AS privacy_customers, has_table_privilege('mcp_reader', 'ai_safe.claim_failure_summary', 'SELECT') AS reader_summary;"
```

Expected: `f`, `f`, `t`. Test actual role logins with `psql` and their configured passwords, and confirm `SELECT * FROM public.customers` returns permission denied. Connections and the customer lookup use fixed SQL; the lookup uses a parameter and a 100-row limit.

**Existing volume:** Compose initialization scripts run only on an empty data directory. Changing `.env` does not change passwords in an existing database. The toolkit does not delete or migrate your volume. Use a separate Compose project and a free host port for a fresh disposable lab, or apply a reviewed migration manually; do not remove an existing volume without understanding data loss.
