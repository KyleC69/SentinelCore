# Security Component Design

## Trust objective

`SentinelCore.Security` prevents unverified or replayed messages from reaching a model. It is fail-closed: missing provenance, missing keys, invalid source pairs, malformed stamps, expired timestamps, invalid HMAC values, and validation exceptions stop the message and require quarantine.

## Boundary separation

Security has a hard project boundary: it does not reference another SentinelCore project. `AddSentinelCore` registers `AddSentinelSecurity`, connecting the standalone module to orchestration.

The WPF host is an approved input source. Generated workflow messages are not inbound operator messages and are not routed through the same entry stamp requirement.

## Message stamps

A message carries two independent stamps:

1. `MessageProvenance` - source id and source type.
2. `MessageSignature` - UTC timestamp, random nonce, Base64 HMAC signature, and an optional key identifier.

The key identifier is optional so legacy stamps keep verifying during migration. Its presence selects the payload shape:

```text
legacy (v1), no key identifier          keyed (v2), key identifier present
---------------------------------------  ---------------------------------------
source id                                v2
source type                              key identifier
RFC 3339 timestamp                       source id
nonce                                    source type
chat role                                RFC 3339 timestamp
message text                             nonce
                                         chat role
                                         message text
```

Fields are joined with newline separators. Signature comparison uses constant-time byte comparison. The payload is self-describing and version-marked, so a later field can be added without ambiguity.

The key identifier is inside the signed payload on purpose: it selects key material, and an attacker must not be able to choose which key validates a message. It never selects a trust tier, a source, or a safety verdict; those come from the verified provenance pair after verification succeeds.

## Source registry

Approved sources are compile-time values in `SentinelSources`:

- WPF operator UI
- deployed Sentinel Core service
- approved external ingest
- internal infrastructure

Both source id and source type must match. The registry has no runtime add/remove API by design.

## Signing keys

`EnvironmentSentinelKeyRegistry` reads key configuration from fixed environment variables exactly once at construction — that is, when the module is first resolved — so a malformed configuration fails there rather than degrading validation at runtime:

| Variable | Meaning |
| --- | --- |
| `SENTINEL_KEY` | The default host key used by legacy (unkeyed) stamps. Unchanged from the previous model. |
| `SENTINEL_KEYS` | A JSON object mapping key identifiers to secrets. Every identifier and secret must be non-empty. |
| `SENTINEL_SIGNING_KEY_ID` | The identifier new messages are signed with. When absent, the host signs legacy unkeyed stamps with the default key. |
| `SENTINEL_REVOKED_KEY_IDS` | A comma-separated identifier list that must be rejected. |

A key map that is not valid JSON, one that deserializes to null, an empty identifier or secret, a signing identifier with no entry, or a signing identifier that is itself revoked all fail when the registry is constructed.

Rotation is configuration, not a code change: point `SENTINEL_SIGNING_KEY_ID` at the new identifier while the previous identifier stays in `SENTINEL_KEYS` for verification. Remove the previous identifier once every stamp it could have produced has aged past the timestamp tolerance. Revocation removes an identifier, or lists it explicitly. Both take effect at the next process start, because key configuration is read once at construction — the same posture the module already takes for the default key. Key material is never logged.

Legacy (v1) stamps verify only while `SENTINEL_KEY` remains configured. A fully keyed host that drops the default key rejects queued legacy stamps as `KeyUnavailable`, so the default key stays in place until no legacy stamp can still arrive.

## Validation sequence

`SentinelSecurityService.Validate`:

1. checks stamp presence and required fields;
2. resolves the verification key: a legacy stamp uses the default key, a keyed stamp must name an unrevoked identifier that is present in the registry;
3. resolves the exact source pair;
4. enforces timestamp tolerance;
5. recomputes and verifies the HMAC over the payload shape the stamp selects;
6. consumes the `(source, nonce)` pair for replay detection;
7. prunes old replay entries.

`VerifyIntegrity` performs the same integrity checks without consuming the nonce and is used at the model boundary. Every key failure is its own rejection class: an unavailable default key, an unknown identifier, and a revoked identifier are recorded distinctly rather than collapsed.

Replay detection is scoped by source as well as nonce, so one source presenting a value cannot invalidate another source's message.

Current defaults:

- timestamp tolerance: 5 minutes
- replay cache: 4,096 `(source, nonce)` entries
- nonce: 16 random bytes

## Workflow checks

```mermaid
flowchart LR
    I["Inbound stamped message"] --> E["Entry Validate<br/>consume nonce"]
    E -->|invalid| Q1["Quarantine / terminate branch"]
    E -->|valid| S["Safety and filters"]
    S --> B["Model-boundary VerifyIntegrity"]
    B -->|invalid or tampered| Q2["Quarantine / terminate branch"]
    B -->|valid| R["Chat routing and model"]
```

Calling the consuming `Validate` twice on the same message would intentionally detect a replay at the second call. Downstream code must use `VerifyIntegrity`.

## Quarantine

`SecureQuarantineStore` writes one JSON file per rejection to a restricted directory. The record contains:

- rejection time/reason/detail;
- role and full message text;
- provenance stamp;
- signature stamp, including the presented key identifier when one was supplied.

The write uses a temporary file followed by replacement/move. The directory ACL is restricted to the process identity on Windows. Records are read from disk in filename order; corrupt/unreadable records are skipped.

The quarantine record intentionally preserves offending content for investigation. Message text is excluded from normal log output; only the file name, reason, and detail are logged.

Default location:

```text
%PROGRAMDATA%\SentinelCore\Quarantine
```

## Service lifetimes

All security services are registered as singletons:

- key registry (one instance serves both the default-key provider and the keyed lookup)
- provenance service, including the process-local replay cache
- quarantine store
- security options

The replay cache is not durable across process restarts. The timestamp window limits the useful replay window, but independent processes need a shared replay store if cross-process replay prevention becomes a requirement. Scoping by source does not change that; it only prevents one source's nonce from colliding with another's.

## Security invariants

- Quarantine persistence is not optional.
- Unknown source/type pairs are treated as one rejection class.
- Unknown and revoked key identifiers are distinct rejection classes and both fail closed.
- The key identifier selects key material only; it never confers a trust tier or a verdict.
- A stamp without a key identifier keeps verifying under the default key, so migration never loses queued or quarantined work.
- Quarantine store failures propagate rather than converting to success.
- Any unexpected entry or model-boundary validation exception is quarantined as an internal error.
- Only approved host code creates signatures.
- The source registry and environment-variable names are intentionally not runtime configuration; key identifiers and secrets are.

