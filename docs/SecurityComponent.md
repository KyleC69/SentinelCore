# Security Component Design

## Trust objective

`SentinelCore.Security` prevents unverified or replayed messages from reaching a model. It is fail-closed: missing provenance, missing keys, invalid source pairs, malformed stamps, expired timestamps, invalid HMAC values, and validation exceptions stop the message and require quarantine.

## Boundary separation

Security has a hard project boundary: it does not reference another SentinelCore project. `AddSentinelCore` registers `AddSentinelSecurity`, connecting the standalone module to orchestration.

The WPF host is an approved input source. Generated workflow messages are not inbound operator messages and are not routed through the same entry stamp requirement.

## Message stamps

A message carries two independent stamps:

1. `MessageProvenance` - source id and source type.
2. `MessageSignature` - UTC timestamp, random nonce, and Base64 HMAC signature.

The canonical HMAC-SHA256 payload is:

```text
source id
source type
RFC 3339 timestamp
nonce
chat role
message text
```

Fields are joined with newline separators. Signature comparison uses constant-time byte comparison.

## Source registry

Approved sources are compile-time values in `SentinelSources`:

- WPF operator UI
- deployed Sentinel Core service
- approved external ingest
- internal infrastructure

Both source id and source type must match. The registry has no runtime add/remove API by design.

## Signing key

`EnvironmentSentinelKeyProvider` reads `SENTINEL_KEY` exactly once on first use and caches the value for process lifetime. Rotation requires process restart. A missing or blank key causes stamping to throw and validation to fail closed.

## Validation sequence

`SentinelSecurityService.Validate`:

1. checks stamp presence and required fields;
2. obtains the signing key;
3. resolves the exact source pair;
4. enforces timestamp tolerance;
5. recomputes and verifies the HMAC;
6. consumes the nonce for replay detection;
7. prunes old replay entries.

`VerifyIntegrity` performs the same integrity checks without consuming the nonce and is used at the model boundary.

Current defaults:

- timestamp tolerance: 5 minutes
- replay cache: 4,096 nonce entries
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
- signature stamp.

The write uses a temporary file followed by replacement/move. The directory ACL is restricted to the process identity on Windows. Records are read from disk in filename order; corrupt/unreadable records are skipped.

The quarantine record intentionally preserves offending content for investigation. Message text is excluded from normal log output; only the file name, reason, and detail are logged.

Default location:

```text
%PROGRAMDATA%\SentinelCore\Quarantine
```

## Service lifetimes

All security services are registered as singletons:

- key provider
- provenance service, including the process-local replay cache
- quarantine store
- security options

The replay cache is not durable across process restarts. The timestamp window limits the useful replay window, but independent processes need a shared replay store if cross-process replay prevention becomes a requirement.

## Security invariants

- Quarantine persistence is not optional.
- Unknown source/type pairs are treated as one rejection class.
- Quarantine store failures propagate rather than converting to success.
- Any unexpected entry or model-boundary validation exception is quarantined as an internal error.
- Only approved host code creates signatures.
- The source registry and environment-variable key name are intentionally not runtime configuration.

