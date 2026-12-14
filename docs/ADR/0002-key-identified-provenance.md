# ADR-0002: Key-identified provenance

- **Status:** WITHDRAWN
- **Date:** 2026-12-13
- **Withdrawn:** 2026-12-14
- **Area:** provenance and the signing key

## Context

While designing a fan-in Inlet for authorized automated systems, the question was raised whether a single shared signing key is sufficient once more than one system can submit signals. A proposal followed to add a key identifier to the signature stamp, a second payload shape carrying that identifier, and a key registry supporting rotation and revocation.

## Decision

None. The proposal was withdrawn before it became the intended design.

## Withdrawal rationale

1. **The signing key is created at install and is not code.** It is an install-time artifact held by the host. Treating it as a registry entry inverted where it comes from.
2. **The trust decision is already a composition**, and a key registry is not part of it. A message is accepted when the claimed source is registered *for this host*, the claimed source matches the registry entry, and the message verifies against the host key. Adding a fourth concept did not strengthen that; it obscured it.
3. **Rotation and revocation were the only genuine benefits**, and neither is a current requirement. Introducing a second payload shape to obtain them put a frozen security contract at risk for no present gain.
4. **The payload is a frozen contract.** Every queued, retried, and quarantined message re-verifies against it. A proposal that alters it must be justified by a requirement, not by an anticipated one.

## Consequences

- The signing key remains a single install-created environment value, read once per process.
- The signature stamp carries timestamp, nonce, and signature, and nothing else.
- There is one canonical payload and one payload shape.
- The **Source Registry** remains the only registry, and it registers **Signal Sources**, not keys.
- If per-source keys, key rotation, or key revocation become real requirements, this record is the place that requirement starts from — together with the migration plan a payload change would demand.

## Verification

Not applicable. No implementation of this decision was retained.
