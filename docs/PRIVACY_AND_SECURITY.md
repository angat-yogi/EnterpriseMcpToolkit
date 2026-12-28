# Privacy and security

`AesEncryptionService` uses AES-256-GCM, a random 12-byte nonce for each encryption and a 16-byte authentication tag. The payload is base64 of nonce, tag and ciphertext. Tests cover round-trip, distinct nonces, incorrect keys and tampering. The 32-byte key comes from configuration; use user secrets locally and a managed secret store in a real deployment. Losing or exposing the key compromises availability or confidentiality; this demo has no key rotation or associated-data binding.

```mermaid
flowchart LR
 N[Synthetic customer number in prompt] --> A[Model sees number]
 A --> T[MCP tool argument]
 T --> D[Restricted detail query]
 D --> E[AES-GCM encrypts identifiers]
 E --> O[Model sees ciphertext plus other claim attributes]
 K[Local secret key] --> E
 E --> R[Trusted code with same key may decrypt]
```

Encrypting a tool response does not protect a sensitive identifier already in the user's prompt or tool arguments. Randomized encryption is reversible with the key and does not anonymize status, diagnosis flags, version, error codes, or potentially identifying combinations. Aggregate reports can also reveal information about small groups; this demo has no suppression threshold. MCP cannot transparently decrypt a model response before rendering in every client. A trusted application layer would be required for complete pre-model tokenization and post-model rehydration. Encryption alone does not establish HIPAA compliance. Do not use real customer data.

Raw claim access is a synthetic-only opt-in and is not an authorization mechanism; enabling it makes identifiers visible to the model. The separate privacy database role can access synthetic detail even when the raw tool is disabled. The server trusts local users and model-selected arguments; it has no user identity, authorization, audit log, prompt-injection defense, transport protection or robust production error redaction. Do not expose it remotely. Treat all tool inputs and outputs as untrusted and avoid logging sensitive material.
