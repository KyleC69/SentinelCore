# ADR-0002: Key-identified provenance

- **Status:** Accepted
- **Date:** 2026-12-13
- **Refactor:** fan-in inlet and per-source key custody

## Context

Provenance signs every inbound message with one host-held HMAC key (`SENTINEL_KEY`). That is sufficient while the operator UI is the only entry point. It stops being sufficient the moment an **Inlet** admits authorized automated systems:

1. **Key custody becomes shared.** Every sender holding the one key can stamp any registered `SourceId`, so the signature proves "someone with the key" rather than "this source". Mutual impersonation is possible by construction.
2. **Rotation is a redeploy.** There is no way to introduce or retire a key without invalidating every message in flight, and no way to revoke a single compromised sender.
3. **`MessageProvenance` is `(SourceId, SourceType)` only.** Nothing identifies the key that signed, so a rejection cannot be attributed to a caller.
4. **Replay detection is keyed by nonce alone.** With several key holders, one source's nonce can collide with — and thereby reject — another source's legitimate message.
5. **The source registry is compile-time.** Adding an automated source is a build, not an operation.

## Decision

**The signature stamp carries an optional key identifier, and the identifier is inside the signed payload.**

- `MessageSignature` gains a trailing optional `KeyId`. Stamps without it are legacy (v1) stamps; stamps with it are keyed (v2) stamps.
- The payload shape is derivable from the stamp: no identifier means the v1 payload; an identifier means the v2 payload, which begins with a `v2` marker followed by the identifier and then the existing fields. A later field can therefore be added without ambiguity.
- Because the identifier is signed, an attacker cannot select which key validates a message.
- `ISentinelKeyRegistry` extends the existing key provider: it supplies the default key for legacy stamps, resolves key material by identifier, names the active signing identifier, and reports revocation. `EnvironmentSentinelKeyRegistry` reads `SENTINEL_KEY` (unchanged default), `SENTINEL_KEYS` (JSON identifier-to-secret map), `SENTINEL_SIGNING_KEY_ID` (active signing identifier), and `SENTINEL_REVOKED_KEY_IDS` (revocation list).
- Configuration is validated at construction, so a malformed map fails when the module is resolved rather than degrading validation.
- Rotation: move the signing identifier to the new key while the previous identifier remains for verification; drop the previous identifier once its stamps have aged past the tolerance. Revocation: remove or list the identifier, and every message signed with it fails closed. Both apply at the next process start, because key configuration is read once at construction — the posture the module already takes for the default key.
- Replay detection is scoped by `(SourceId, nonce)`.
- New rejection classes: `UnknownKey` and `KeyRevoked`. Both quarantine, and a quarantined record carries the presented identifier.
- The key identifier selects key material **only**. It never confers a trust tier, a source, a verdict, or a policy bypass.

## Consequences

**Positive**

- Provenance can distinguish sources under separate secrets, which is the precondition for admitting automated systems.
- Rotation and revocation are operations rather than deployments: they need no code change and no rebuild, though they take effect at the next process start.
- A rejection names the key that presented it, which makes quarantine records attributable.
- Legacy stamps keep verifying, so migration loses no queued or quarantined work — provided the default key stays configured until no legacy stamp can still arrive.

**Negative / accepted**

- Two payload shapes must be maintained for the migration window. The v1 shape is frozen; only the v2 shape may grow.
- An unsupported future version surfaces as `InvalidSignature` rather than its own failure class, because the version is derived from the stamp and there is nothing to report separately today. A distinct failure becomes meaningful only when the stamp itself carries a version field.
- Replay detection remains process-local. Scoping by source removes accidental cross-source collisions but does not make the cache span processes; that remains a separate requirement.
- Revocation is not hot: a running process keeps the configuration it read at construction until it restarts. The default-key model already had this property, and hot reload would add a new attack surface.
- **A key is not yet bound to a source.** Any registered identifier verifies any registered source pair, so separate secrets distinguish *who signed* but do not yet prevent one key holder from claiming another source. Binding keys to sources arrives with the source-registry change; until then the separation is accountability, not isolation.
- A key map in an environment variable is a deployment secret surface. Key material must never be logged, and the process environment is trusted at the same level as the host key is today.

## Verification

The behavior is expressed through the security contract: a keyed stamp verifies only under its own identifier, tampering with the identifier invalidates the signature, a legacy stamp still verifies during migration, an unknown identifier and a revoked identifier are distinct quarantine reasons, and a nonce consumed for one source does not reject another source's message.
