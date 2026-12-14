# Case Flow Engine Protocol

**Class:** Protocol (Invariant Authority)
**Status:** Current

This document states behaviour that must remain true regardless of implementation. The Engine's implementation is the authority for how these invariants are achieved.

## Ownership invariants

1. **One owner.** The Case Flow Engine is the only component permitted to change a case's status.
2. **No second writer.** No agent, workflow, host, or UI may write case status directly, including through persistence.
3. **No reasoning.** The Engine never selects a tool, calls a model, or decides what the case *should* be. It validates what the caller asks for.
4. **The vocabulary is closed.** Status values are those defined by the lifecycle and nothing else. New values are a deliberate vocabulary change, not a local addition.

## Transition invariants

1. **Every transition is validated before it is applied.**
2. **An invalid transition is refused**, and the refusal surfaces as an error at the public boundary rather than being repaired, approximated, or silently ignored.
3. **A transition and the state change it authorizes are atomic.**
4. **Every case begins in Open.**
5. **Closed has no outgoing transitions.**
6. **The permitted edges are exactly the following.** Any edge not listed is refused.

| From | Permitted targets |
| --- | --- |
| Open | Analysis, Cancelled |
| Analysis | Investigation, AwaitingInput, Blocked, Cancelled |
| Investigation | Review, AwaitingInput, Blocked, Escalated, Alerted, Cancelled |
| Review | Complete, Investigation, AwaitingInput, Escalated, Cancelled |
| AwaitingInput | Investigation, Escalated, Cancelled |
| Escalated | Investigation, AwaitingInput, Blocked, Alerted, Cancelled |
| Alerted | Escalated, Blocked, Cancelled |
| Blocked | AwaitingInput, Escalated, Alerted, Cancelled |
| Complete | Closed |
| Cancelled | Closed |
| Closed | none |

## Integrity invariants

1. **Interrupted runs do not advance a case.** A case keeps the last state it validly reached; the Engine never transitions it to compensate for work that did not complete.
2. **The Engine is required.** A host that cannot reach its case data cannot run the platform. There is no disconnected mode and no null-object fallback.
3. **Concurrency is resolved deterministically.** Two conflicting attempts on one case do not resolve by silent last-write-wins.
4. **Registration is idempotent.** Registering the Engine's services repeatedly replaces rather than duplicates.

## Persistence invariants

1. **Persistence belongs to the Engine's project.** Entity and database types do not cross into the orchestration layer.
2. **Capability and adoption are distinct.** A store may be implemented and correct while the workflow does not yet call it. That is an integration boundary, not a defect in the store and not evidence the store is unused.
3. **No partial writes are observable.** A case and its related records are created or not created together.

## UI interaction invariants

1. A UI may only offer transitions the Engine reports as permitted.
2. A UI never writes status; it requests a transition.
