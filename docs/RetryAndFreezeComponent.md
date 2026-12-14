# Retry and Freeze Component Design

**Status:** design only. None of the behaviour described here — re-entry, freeze-and-succeed, lineage, the audit record, or the work queue — is implemented.

## Objective

A **Signal** that was removed or blocked and then cleared for retry has no legal way back into the pipeline. Every lifecycle route back toward work lands *after* the Safety Gate, so a retry either bypasses safety or does not happen. At the same time, mutating the original **Case** to reflect a retry destroys the state a decision was made against.

Two rules resolve this together: a retry is a **new Case** that enters at the head of the pipeline, and everything it replaces is **frozen** and linked forward to the retry's output.

## Re-entry invariant

A retry is an ordinary submission:

- It is freshly signed, with a new nonce and the current key identifier.
- It carries no inherited safety verdict; prior safety metadata is stripped, so `SafetyExecutor` must re-earn its result.
- It carries the identity of the original it descends from.
- It enters at the first gate, so Provenance, Security, and Safety apply exactly as they do to a first submission.

No re-entry transition is added to the lifecycle. The **Case Flow Engine** keeps its transition table unchanged and remains the only writer of **Case Status**.

## New Case per retry

- The blocked or removed predecessor keeps its terminal status.
- The retry opens a new **Case** at `Open`, which then flows through `Analysis` in the normal way.
- The successor records the predecessor it descends from, so the chain reads in both directions.
- A **Lineage Root** identifier is shared by every Case in the chain, so the transcript, evidence, Attention Items, and audit records follow one thread instead of fragmenting.

## Freeze-and-succeed

- A Case is superseded, never overwritten: the predecessor row is frozen with a reason, a freeze timestamp, and a forward reference to its successor.
- Freezing is owned by the Case Flow Engine, not by a soft flag each caller interprets: a frozen Case rejects every transition, including terminal ones, and the refusal is recorded.
- A frozen object keeps its identity and is retained forever as part of the investigation's evidence.
- The forward link from each frozen object to the output that replaced it is written as a fact **at freeze time, in the same transaction**. It must be recorded, never inferred later.
- Uniqueness is enforced only over the active row in a lineage, so a lineage can hold one active Case and any number of frozen predecessors.

Consequence for ordering: the successor cannot be created before the freeze decides what it supersedes.

## Audit record

- The audit record is the append-only fact log and the sole authority for what happened. The **Case Transcript** becomes a projection over audit records scoped to a lineage, so there is one history with one writer.
- Rows are immutable by database permission, not by convention, and tamper-evident by hash chain: each row hashes the prior hash plus its canonical fields.
- Every row carries actor, source identity, key identifier, and correlation.
- Failure handling follows class: safety, security, and disposition writes fail closed, so the action cannot occur without its record; informational writes may degrade with a visible drop count.
- The audit store inherits the restricted-access posture of Quarantine, because it accumulates full message text.
- Pending work is signalled by a work-item row written in the same transaction as the fact. The audit log is never scanned to discover work.

## Work queue

- Pending work is claimed under a lease (`Pending` to `Claimed`, with owner and expiry) and carries an idempotency key, so a crash or a second instance cannot double-dispatch.
- Expired leases are reclaimed.
- A Critical lane drains before bulk, so an urgent retry never waits behind a volume backlog.
- Each lineage has a bounded retry budget with decreasing backoff and a terminal disposition on exhaustion, so a repeatedly blocked Signal cannot become an alert generator.
- The dispatcher and reconciliation poller live in the headless host, not the operator UI, so retries and backlog continue when no operator session exists.
- System-generated retries use a distinct registered internal **Signal Source**. System provenance confers origin clarity, never a verdict.

## Safety chokepoint and blocked recording

- Every path from every entry point to any model traverses the Safety Gate. This is the invariant the implementation must satisfy, and it is to be asserted as a graph property by test rather than documented in a comment, so adding a route later cannot quietly reopen a bypass.
- A blocked verdict yields the operator notice and, when a Case exists, advances it to `Blocked` through the Case Flow Engine.
- When no Case exists, a blocked refusal still leaves an audit record. A block that produces nothing but a transient notice is not a record.

## Schema

- Case lineage columns: root identity, predecessor reference, freeze reason, freeze timestamp, successor reference.
- A filtered unique index enforcing at most one active Case per lineage root.
- A replacement link recording which frozen objects a successor's output replaced, queryable in both directions.
- An append-only audit record table with hash chain, actor, source identity, key identifier, and correlation.
- A work-item queue table with claim state, lease expiry, priority lane, attempt count, and idempotency key.
- Optimistic concurrency on case rows, so two hosts cannot silently overwrite a transition.
- Changes arrive as a new numbered script; existing scripts are never edited, because databases have already taken them.

## Out of scope

- Reopening a `Closed` Case. Closing is a one-way door in the current vocabulary.
- Multi-approver sign-off and approval workflows beyond the disposition recorded on an Attention Item.
- Archival, compaction, or retention policy for the audit record.
