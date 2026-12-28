# Architecture

```mermaid
sequenceDiagram
 participant U as User
 participant A as Codex agent/client
 participant M as MCP host
 participant D as Restricted database views
 U->>A: Investigate failures
 A->>M: tools/list
 M-->>A: Tool schemas
 A->>M: tools/call aggregate tools
 M->>D: Fixed SELECT statements
 D-->>M: Aggregate rows
 M-->>A: Results
 A-->>U: Findings and recommended checks
```

```mermaid
flowchart LR
 M[MCP host] --> R[Reader role]
 R --> V[ai_safe aggregate views]
 P[Privacy service] --> T[Privacy role]
 T --> W[Limited synthetic detail view]
 V --> B[(Base tables)]
 W --> B
 X[Direct SELECT on base tables] -. denied .- R
 X -. denied .- T
```

The host registers tools and dependencies; database services implement fixed queries; privacy provides authenticated encryption; email implements an independent provider interface. The model sees tool responses and any arguments it supplies. The default HTTP host has no authentication or authorization, so local loopback is the intended boundary.

## Proposed remote architecture — not implemented

```mermaid
flowchart LR
 A[Authorized client] --> G[Identity-aware gateway and TLS]
 G --> Z[Policy and per-tool authorization]
 Z --> H[MCP host]
 H --> D[(Restricted database)]
 H --> L[Central audit system]
 H --> K[Managed secret store]
```

A real deployment needs threat modeling, identity verification, audience-bound tokens, tool-level authorization, network restrictions, secret rotation, rate limits, audit logging, tenant isolation, monitoring and incident response. No claim of production readiness is made.
