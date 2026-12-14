# Retry and Freeze Design

**Class:** Design (Intent Authority)
**Status:** Design only — not implemented

## Purpose

Two things must be true at once when a Signal is blocked or removed and later cleared: the retry must face the same trust boundaries as a first submission, and the state the original decision was made against must never be lost.

Today neither holds. There is no legal route from a terminal outcome back to active processing, so a retry either bypasses the Safety Gate or does not happen. And reflecting a retry by changing the original case destroys the evidence the platform exists to preserve.

## Objectives

- Admit a cleared retry at the front of the pipeline, under every trust boundary.
- Preserve the original, exactly as it stood, forever.
- Keep a retry and its original readable as one continuous thread of evidence.
- Make the platform's own actions as attributable as an operator's.

## Design philosophy

- **A retry is a new submission, not a resurrection.** The old decision stands. The new submission earns its own verdict.
- **Nothing is overwritten.** Supersession closes a record; it never edits one.
- **The record is the product.** On a forensic platform the history of a decision is the deliverable, so the fact log outranks every convenience projection over it.
- **Supersession is explicit.** Which case replaced which, and when, is a fact written down at the moment it happens — never inferred afterwards.
- **Retry is bounded.** A Signal that is blocked every time must become a recorded outcome, not a perpetual alert generator.

## Architectural constraints

- The Case Flow Engine remains the only owner of Case Status and the only authority that can freeze a case.
- No re-entry transition is added to the lifecycle. A retry is a new case, so the transition table is unchanged.
- The Signal Source Registry and the install-time signing key are unchanged by retry; a retry is signed as an ordinary submission.
- Audit is append-only and tamper-evident, and is the sole authority for what happened. The case transcript is a projection over it.
- Retry drain and reconciliation must work without an operator session.

## Success criteria

- A cleared retry enters at the first gate and is subject to the same screening as any first submission.
- A superseded case keeps its identity, its status, and its evidence, and rejects further transitions.
- Reading a retry's outcome leads back to everything it replaced, and reading the original leads forward to what replaced it.
- Every retry, freeze, supersession, and disposition is attributable in one history.

## Non-functional requirements

- Freezing and the forward link are recorded in one transaction, so the link can never be missing or wrong.
- Only one case in a lineage is active at a time.
- Concurrent updates to a case are refused rather than silently overwriting one another.
- Work is claimed rather than read, so a crash or a second instance cannot double-dispatch.
- Urgent retries are not queued behind bulk work.

## Long-term direction

Reopening a closed case remains deliberately impossible; closure is a one-way door. Retention and compaction policy for the fact log is a later concern, and it must never be satisfied by editing or deleting records.
