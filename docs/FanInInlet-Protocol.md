# Fan-In Inlet Protocol

**Class:** Protocol (Invariant Authority)
**Status:** Design only — not implemented

This document states behaviour that must remain true regardless of implementation.

## Admission invariants

1. **One admission path.** Admission either accepts a Signal or rejects it with a recorded reason. It never partially admits.
2. **Authenticate before parse.** No parsing, rule evaluation, or model work occurs for an unauthenticated caller.
3. **Identity is established, not claimed.** The authenticated caller maps to a registered source; the caller never supplies its own identity.
4. **Source must be registered for this host.** A valid signature from a source that is not registered for this host is a rejection, not an authorization.
5. **Signature must verify.** Provenance is verified at admission and again at the pipeline entry and model boundary, under the same rules as operator input.
6. **Fail closed.** Unauthenticated, unregistered, policy-violating, key-unavailable, malformed, and internally-failing admissions are all rejections with distinct reasons.
7. **Rejections are durable.** Every rejection lands in Quarantine with enough detail to attribute it to a caller.

## Pipeline invariants

1. **One pipeline.** No entry point carries its own processing path. An admitted Signal enters the existing pipeline at its first gate.
2. **No bypass.** Provenance, integrity, and the Safety Gate apply identically to admitted Signals and to operator input.
3. **Case ownership unchanged.** The Case Flow Engine remains the only owner of Case Status. The Inlet never sets status.
4. **Correlation precedes creation.** Duplicate reports of one event are collapsed before a case exists, so duplicates cannot create cases that must later be merged.
5. **One incident, one investigation.** A correlation window applies per source-reported event; reports inside it attach to the existing investigation.

## Authority invariants

| Capability | Automated source | Operator |
| --- | --- | --- |
| Submit a Signal; open a case | yes, after admission and safety | yes |
| Raise an urgency that demands attention | yes | yes |
| Produce a blocked verdict | only by crossing the Safety Gate; never self-declared | yes |
| Declare that the platform needs input | no | yes |
| Declare escalation for human decision | no | yes |
| Mark an investigation complete | no | yes |
| Dispose of an attention item | no | yes |
| Cancel or close | never | yes |

Automated sources raise urgency. Only a human disposes of it.

## Capacity invariants

1. **Per-source quota** is enforced at admission; exhaustion is a rejection with a reason, never silent loss.
2. **Backpressure never starves the operator surface.** A volume backlog cannot delay an urgent operator-facing alert.
3. **Admission is idempotent per submission.** A retried admission of the same submission does not create a second Signal.
4. **Two instances are safe.** Concurrent admission cannot double-dispatch.

## Operational invariants

- Retry drain, backlog drain, and reconciliation run where no operator session is required.
- Every record written on behalf of an admitted Signal names the source and the key that signed it.
- Two admission paths may quarantine concurrently; quarantine filenames are collision-free and the store is write-restricted.
