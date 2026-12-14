# Retry and Freeze Protocol

**Class:** Protocol (Invariant Authority)
**Status:** Design only — not implemented

This document states behaviour that must remain true regardless of implementation.

## Re-entry invariants

1. **A cleared retry is a newly authorized submission.** New stamp, new nonce, current key.
2. **A retry enters at the first gate.** It crosses Provenance, integrity, and the Safety Gate exactly as a first submission does.
3. **No inherited verdict.** Prior safety metadata is stripped, and the retry must earn its own outcome.
4. **A retry descends from a recorded original.** The identity of the original is carried forward.
5. **System-generated retries are recognizable as system-generated** through provenance, and that provenance confers origin clarity only — never an approval, and never a relaxation of any rule.
6. **Retry is bounded per lineage**, with decreasing backoff and a terminal disposition on exhaustion.

## Lifecycle invariants

1. **A retry opens a new case.** No re-entry transition is added to the lifecycle, and the case status vocabulary is unchanged.
2. **The predecessor keeps its terminal status.** Supersession does not revive it.
3. **The Case Flow Engine is the only owner of case status and the only authority that may freeze a case.**
4. **A frozen case rejects every transition**, including terminal ones, and the refusal is recorded.
5. **At most one case in a lineage is active.**
6. **Freezing is not a soft flag** interpreted by callers; it is enforced by the lifecycle owner.

## Preservation invariants

1. **A frozen record is closed to writes and retained forever** as part of the investigation's evidence.
2. **Identity is retained.** Supersession does not renumber or reuse a record.
3. **The forward link from a frozen record to the output that replaced it is written at freeze time**, in the same transaction, and is never inferred later.
4. **The successor references its predecessor**, so the lineage reads in both directions.
5. **Every case in a lineage shares a stable lineage root.**

## Record invariants

1. **The fact log is append-only.** Records are never modified or deleted, including those belonging to frozen entities.
2. **The fact log is tamper-evident.** Each record is bound to its predecessor.
3. **The case transcript is a projection** over the fact log, scoped to a lineage. There is one history and one writer.
4. **Record failures follow class.** Actions establishing safety, security, or disposition fail closed — the action does not occur without its record. Informational records may degrade, visibly.
5. **Pending work is signalled explicitly at the moment it is created**, never discovered by scanning the fact log.
6. **Every record names the actor**, the source identity, the key that signed, and the correlation.

## Dispatch invariants

1. **Work is claimed, not read.** Claim and lease precede dispatch, so a crash or a second instance cannot double-dispatch.
2. **Expired claims are reclaimed.**
3. **Urgent work drains ahead of bulk work.** An urgent retry never waits behind a volume backlog.
4. **Dispatch is idempotent per work item.**
5. **Drain and reconciliation do not require an operator session.**

## Safety chokepoint invariant

A retry is not a special case. The invariant that no path from any entry point to any model avoids the Safety Gate holds for retries, re-entry, and system-generated submissions exactly as it holds for operator input.
