---
title: "Message Provenance Security Component"
status: Active
component: SentinelCoreSecurity
last_updated: 2026-11-29
version: v2.0
---

# SentinelCore Message Provenance Security Component

This document is the reference for the message-provenance security module: how messages are signed, how signatures are validated before a model sees a message, how rejected messages are quarantined, and which parts are planned work.

**Project:** `SentinelCore.Security` — source lives in `projects/SentinelCore.Security/` inside the repository root and is a member of `SentinelCore.slnx`.

**Root namespace:** `SentinelCore.Security`

**Project dependencies:** NuGet `Microsoft.Extensions.AI.Abstractions`, `Microsoft.Extensions.DependencyInjection.Abstractions`, and `Microsoft.Extensions.Logging` only. The module has no project references: `SentinelCore.Security.csproj` states it must not depend on any other SentinelCore project; it is a standalone library and a dependency of `SentinelCore.Orchestrations`.

**Decision record:** [ADR-008](./ADR/008-Message-Provenance-Security-Module.md)

**Locked patterns:** PL-10 in [../architecture/pattern-lock.md](../architecture/pattern-lock.md)

Use this document when changing provenance stamping, validation points, quarantine behavior, or the fixed source registry, and when planning the SentinelCoreService input pathway.

## Implementation Status

The module began as an unscoped proof of concept and has been formalized around a fixed, build-time source registry. The current split:

| Capability | Status |
| --- | --- |
| HMAC-SHA256 provenance service (`SentinelSecurityService`) | Implemented |
| Provenance stamp (`MessageProvenance`, source pair) stamped by approved entry points | Implemented |
| Separate signature stamp (`MessageSignature`) covering source, timestamp, nonce, role, and text | Implemented |
| Fixed source registry (`SentinelSources`, locked at build time) | Implemented |
| File-backed quarantine store (`SecureQuarantineStore`) with ACL-protected folder | Implemented |
| Workflow entry gate (`ProvenanceGateExecutor`) with fail-closed dead end | Implemented |
| Model-boundary integrity re-check (`SecurityGate`) | Implemented |
| Operator UI stamping (`CoreChatViewModel`) | Implemented |
| DI registration (`AddSentinelSecurity`, wired by `AddSentinelCore`) | Implemented |
| Quarantine browser UI page | Planned |
| SentinelCoreService signed input pathway | Planned (source registered; transport not implemented) |

## Purpose and Threat Model

Sentinel Core accepts investigation input from the operator UI today and is designed to accept input from several external sources. The security module gives every message that enters the system through an approved pathway a verifiable origin, and keeps everything else out of the model pipeline.

Goals:

1. **Provenance** — every message entering through an approved entry point is stamped with a `MessageProvenance` source pair verified against the fixed registry, plus an HMAC signature that binds the source, a timestamp, a per-message nonce, and the message contents.
2. **Pre-model validation at multiple points** — signatures are validated before a model ever sees a message: once at the workflow entry gate (nonce-consuming) and again at the model boundary (non-consuming integrity re-check).
3. **Fail-closed containment** — a message that arrives through an unapproved point, carries no stamp, carries an invalid stamp, or fails any validation check is quarantined unchanged and never reaches a model.

| Threat | Mitigation |
| --- | --- |
| Content injected through an unapproved entry point | Entry gate `Validate`; unsigned or unregistered-source messages dead-end before `SafetyExecutor` |
| Tampering in transit or in-process | HMAC covers source id + source type + timestamp + nonce + role + text; `VerifyIntegrity` re-check at the model boundary catches post-gate tampering |
| Forged source identity | The source pair must be present in the build-time `SentinelSources` registry; unknown pairs and type mismatches both fail closed (`UnknownSource`) |
| Replay of a captured message | Per-message nonce consumed at entry validation (`ReplayDetected`) |
| Stale or future-dated capture | The signature stamp must fall inside ±`TimestampTolerance` (default 5 minutes) |
| Malicious content echoed into logs | Quarantine logging deliberately excludes message content |
| Key unavailable (misconfiguration or incident response) | Validation fails closed (`KeyUnavailable`) and the message is quarantined; stamping throws instead of producing unverifiable stamps |

## Module Layout

| Path | Role |
| --- | --- |
| `Provenance.cs` | `MessageProvenance` source-pair stamp record, `ProvenanceFailure` reasons, `ProvenanceValidationResult`, `WithProvenance`/`GetProvenance` extensions |
| `Signature.cs` | `MessageSignature` stamp record (timestamp, nonce, HMAC), `GetSignature`/`WithSignature` extensions |
| `MessageStamps.cs` | Shared `AdditionalProperties` read/write primitives every stamp type delegates to |
| `ISentinelSecurityService.cs` | Signing/validation surface (`Stamp`, `Validate`, `VerifyIntegrity`) |
| `SentinelSecurityService.cs` | HMAC-SHA256 implementation, canonical payload, replay nonce cache |
| `SentinelSecurityOptions.cs` | Module configuration (replay cache size, quarantine directory, timestamp tolerance) |
| `Cryptography/ISentinelKeyProvider.cs` | Process-boundary key abstraction (fail closed) |
| `Cryptography/EnvironmentSentinelKeyProvider.cs` | Reads the key from the fixed `SENTINEL_KEY` environment variable, once per process |
| `Sources/MessageSource.cs` | Registered source record (`SourceId`, `SourceType`, `DisplayName`) |
| `Sources/SourceType.cs` | Fixed source-type list (`LocalOperator`, `DeployedService`, `ExternalSource`, `Internal`) |
| `Sources/SentinelSources.cs` | Fixed registry of approved sources, locked at build time |
| `Quarantine/IQuarantineStore.cs` | Quarantine abstraction, snapshot record, and `RecordQuarantined` event |
| `Quarantine/QuarantineRecord.cs` | Snapshot record: role, text, stamps, and event details, exactly as they arrived |
| `Quarantine/SecureQuarantineStore.cs` | File-backed, ACL-protected JSON store; logs via `ILogger`, raises `RecordQuarantined` |
| `Infrastructure/DependencyInjection/SentinelSecurityServiceExtensions.cs` | `AddSentinelSecurity` DI registration |

## Provenance Stamps

Two stamps are carried on `ChatMessage.AdditionalProperties` — the same stamping mechanism used for ChatType:

| Stamp | Key | Contents |
| --- | --- | --- |
| `MessageProvenance` | `"provenance"` | `SourceId` (registered GUID), `SourceType` (fixed list value) |
| `MessageSignature` | `"signature"` | `TimestampUtc`, `Nonce` (Base64 of 16 random bytes), `Signature` (Base64 HMAC-SHA256) |

The entry point stamps the provenance pair first (through the `WithMessageSource` extension in `SentinelCore.Orchestrations.Models`), then asks `Stamp` to compute and attach the signature. Neither stamp is serialized to AI providers; the metadata is local to the process.

## Canonical Payload and Signature

```text
<sourceId "D" format>\n<sourceType name>\n<timestampUtc "O", invariant culture>\n<nonce>\n<chat role value>\n<message text>
```

- UTF-8 encoded; signed with HMAC-SHA256 using the UTF-8 bytes of the shared key.
- The signature is stored Base64 and compared with `CryptographicOperations.FixedTimeEquals` (constant time).
- The timestamp uses the round-trip `"O"` format with `InvariantCulture` so stamping and verification agree byte-for-byte.

## Validation Pipeline

Both APIs run the same ordered integrity checks; each failure short-circuits to a failed `ProvenanceValidationResult`:

| Order | Check | Failure |
| --- | --- | --- |
| 1 | Message is not null | `MissingProvenance` |
| 2 | A provenance stamp is present | `MissingProvenance` |
| 3 | A signature stamp is present and required fields are non-empty | `MalformedProvenance` |
| 4 | Key is obtainable from `ISentinelKeyProvider` | `KeyUnavailable` |
| 5 | Source pair is present in the fixed registry (id and type both match) | `UnknownSource` |
| 6 | Timestamp within ±`TimestampTolerance` | `ExpiredTimestamp` |
| 7 | HMAC matches recomputed signature | `InvalidSignature` |
| 8 | (`Validate` only) Nonce not previously consumed | `ReplayDetected` |

Two validation surfaces exist deliberately:

| API | Consumes the nonce | Intended use |
| --- | --- | --- |
| `Validate` | Yes | Outermost entry points; enables replay detection |
| `VerifyIntegrity` | No | Downstream re-checks; a message already validated at the entry point must not trip replay detection |

If validation itself throws, callers treat the message as `InternalError` and quarantine it — the module fails closed even against its own defects.

## Validation Points

| # | Point | Surface | API | Consumes nonce | Failure behavior |
| --- | --- | --- | --- | --- | --- |
| 1 | Operator UI entry | `CoreChatViewModel.SendAsync` | `Stamp(msg)` | — | Stamp throws when the key is unavailable or the source pair is not registered; the send aborts. The UI stamps `WithMessageSource(SentinelSources.CoreUi)`, then the chat type, then the signature |
| 2 | Workflow entry gate | `ProvenanceGateExecutor` (first node of `TheCoreWorkflow`) | `Validate` | Yes | Quarantine + user-visible rejection notice + `null` return; conditional edge filters `null`, so the message dead-ends |
| 3 | Model boundary re-check | `SecurityGate`, after the safety, whitelist, and pattern filters and immediately before routing or any model contact | `VerifyIntegrity` | No | Quarantine + rejection notice + `null`; the outgoing `ProvenanceGatePassed` edge filters `null`, so the message never reaches `ChatTypeRouterExecutor` |
| 4 | SentinelCoreService input pathway | Not implemented | `Validate` | Yes | Planned — see below |

## Workflow Integration (MAF Semantics)

- The gate is the first node: `TheCoreWorkflow` builds `new WorkflowBuilder(executors.ProvenanceGateExecutor)` and wires `AddEdge<ChatMessage>(executors.ProvenanceGateExecutor, executors.SafetyExecutor, ProvenanceGatePassed)` where the condition is `output is not null`.
- In MAF, the handler **return value** flows across conditional edges; `YieldOutputAsync` only feeds the output stream registered with `WithOutputFrom`. A rejected message yields a rejection notice for the user, returns `null`, matches no outgoing edge, and dead-ends.
- `ProvenanceGateExecutor` and `SecurityGate` follow the executor template conventions: `[YieldsOutput(typeof(ChatMessage))]`, sealed `partial` class, conventional constructor, `[MessageHandler] HandleChatMessageAsync` returning `ValueTask<ChatMessage?>`, and `ExecutorOutputPolicy.CreateExplicitYieldsOnly()`.
- The gates quarantine through `IQuarantineStore`. The store logs the quarantine event itself, so the gates do not duplicate the report — the store is the single source of quarantine logging.

## Quarantine Design

- `IQuarantineStore.Quarantine(message, reason, detail)` persists a snapshot of the message's signed content — chat role, text, and both stamps exactly as they arrived — returns a `QuarantineRecord(QuarantinedAtUtc, Reason, Detail, Role, Text, SourceId, SourceType, StampTimestampUtc, Nonce, Signature)`. The full message object is not retained.
- `SecureQuarantineStore` writes records atomically (temp file + move) into `SentinelSecurityOptions.QuarantineDirectory` (default `CommonApplicationData\SentinelCore\Quarantine`) and creates the directory with a Windows ACL that grants access to the process identity only. A configured directory is mandatory: an empty value throws, because quarantine persistence is never optional.
- Every quarantine event is logged once through `ILogger` at Warning level as `[SentinelSecurity] Message quarantined to {file}. Reason: ... Detail: ...` — **message content is deliberately excluded** because quarantined content may be malicious.
- The store raises `RecordQuarantined` after each event, so a future quarantine browser can observe quarantines live; observer failures are logged and do not lose the record.
- `Records` reads all persisted records back from disk, oldest first; unreadable or corrupt records are skipped rather than failing the read.
- Persistence is durable across restarts; nothing beyond the write itself is retained in memory.

## Key Management

- The shared key comes from the process boundary: `EnvironmentSentinelKeyProvider` reads the fixed environment variable `SENTINEL_KEY` (`EnvironmentSentinelKeyProvider.DefaultVariableName`). The variable name is locked and is not configurable through options.
- The key is read exactly once, lazily on the first key request, and cached for the provider's lifetime: changing or rotating the key requires a new process start — an intentional security measure. Callers must never log the key.
- Stamping without a key throws `InvalidOperationException`; validation without a key returns `KeyUnavailable` and the message is quarantined. Both directions fail closed.
- Planned: a secret-store/DPAPI-backed provider and per-source keys.

## Source Registry (Fixed)

- `SentinelSources` is a hardcoded, build-time registry of approved `MessageSource` values. There is deliberately no runtime registration, revocation, or configuration: provenance validation verifies a message's source pair against these values and nothing else. Changing the registry requires shipping a new build.
- The shipped sources:
  - `SentinelSources.CoreUi` (`SourceType.LocalOperator`) — the WPF operator host
  - `SentinelSources.CoreService` (`SourceType.DeployedService`) — the deployed Windows service (pathway pending)
  - `SentinelSources.ExternalIngest` (`SourceType.ExternalSource`) — approved external input source
  - `SentinelSources.Internal` (`SourceType.Internal`) — internal Sentinel infrastructure messaging
- Stamping an unregistered source pair throws; validating one fails with `UnknownSource` and quarantines the message. An identifier registered without its locked type is the same failure as an unknown identifier.
- Message-source attribution and the security stamp share one mechanism: `WithMessageSource` writes the `MessageProvenance` stamp that `Stamp` signs and `Validate`/`VerifyIntegrity` verify.

## DI Registration

`AddSentinelSecurity(this IServiceCollection, Action<SentinelSecurityOptions>? configure = null)` registers all services as **singletons** so the replay cache and the quarantine store are shared process-wide:

| Service | Implementation |
| --- | --- |
| `SentinelSecurityOptions` | Configured instance (defaults: `MaxReplayCacheSize` 4096, `TimestampTolerance` 5 minutes, quarantine folder under `CommonApplicationData`) |
| `ISentinelKeyProvider` | `EnvironmentSentinelKeyProvider` (fixed `SENTINEL_KEY` variable) |
| `ISentinelSecurityService` | `SentinelSecurityService` (validates options invariants at construction) |
| `IQuarantineStore` | `SecureQuarantineStore` (resolves `ILogger<SecureQuarantineStore>` for quarantine logging) |

`AddSentinelCore` calls `AddSentinelSecurity()` after executor registration. The registration never builds a service provider and never registers logging (PL-4).

## SentinelCoreService Input Pathway (Planned)

The `SentinelCoreService` Windows service is intended to send signed investigation requests to The Core. Current state:

- It already has a registered identity in the fixed registry: `SentinelSources.CoreService` (`SourceType.DeployedService`).
- The transport pathway is **not implemented**, and the service scaffold is not currently a solution project.
- The service targets .NET Framework 4.8 and therefore cannot reference the `net10.0` `SentinelCoreSecurity` assembly. When the pathway is built, either the canonical-payload + HMAC signing is implemented inside the service against the same payload contract, or the signing core is moved to a compatible shared target. That decision belongs to the pathway work and must be recorded before implementation.
- The receiving entry point will run the consuming `Validate` at ingestion, so service messages get replay detection and full validation at the boundary.

## Limitations and Future Work

- The replay nonce cache is per-process; cross-process replay detection requires a shared durable store.
- One shared symmetric key covers all senders and is fixed for the process lifetime; per-source asymmetric signing and key rotation without restart are possible later evolutions of the same payload contract.
- `AdditionalProperties` stamps are process-local metadata and are not serialized to AI providers.
- A quarantine browser page is planned; until it ships, records are observable through `IQuarantineStore.Records` and `RecordQuarantined`.

## Tests

| Test class | Coverage |
| --- | --- |
| `SentinelCore.Tests/Security/ProvenanceServiceTests.cs` | Stamp/validate round trip, tampered text, unsigned, unknown source pair, replay, repeatable integrity re-check, backdated stamp, key unavailable, stamping failure contracts, environment key provider fail-closed |
| `SentinelCore.Tests/Security/QuarantineStoreTests.cs` | As-is snapshot storage, warning without content echo, `Records` read-back, `RecordQuarantined` event |

## Related Documents

- [ADR-008 — Message Provenance Security Module](./ADR/008-Message-Provenance-Security-Module.md)
- [SolutionArchitecture.md](./SolutionArchitecture.md) — project membership and dependency rules
- [../architecture/pattern-lock.md](../architecture/pattern-lock.md) — PL-10 locked rules
- [OrchestrationComponent.md](./OrchestrationComponent.md) — gate placement in `TheCoreWorkflow`
- [PersistenceComponent.md](./PersistenceComponent.md) — factory rules for future durable stores

## Related Documents

- [ADR-008 — Message Provenance Security Module](./ADR/008-Message-Provenance-Security-Module.md)
- [SolutionArchitecture.md](./SolutionArchitecture.md) — project membership and dependency rules
- [../architecture/pattern-lock.md](../architecture/pattern-lock.md) — PL-10 locked rules
- [OrchestrationComponent.md](./OrchestrationComponent.md) — gate placement in `TheCoreWorkflow`
- [PersistenceComponent.md](./PersistenceComponent.md) — factory rules for future durable stores

## Change Table

| Version | Date | Author | Change summary |
| --- | --- | --- | --- |
| 1.0 | 2026-11-20 | Copilot | Initial reference for the formalized provenance security module. |
| 2.0 | unknown | Kyle Crowder | Aligned with the restructured module: fixed build-time source registry replaces the identity registry stub; separate `MessageSignature` stamp on its own `AdditionalProperties` key; file-backed `SecureQuarantineStore` with ACL-protected folder and snapshot records; key provider reads the locked `SENTINEL_KEY` variable once per process; canonical payload, failure reasons, validation order, and validation points updated; module source moved to `projects/SentinelCore.Security`; model-boundary gate renamed `SecurityGate`. |
