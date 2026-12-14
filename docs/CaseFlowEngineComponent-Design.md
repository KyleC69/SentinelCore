# Case Flow Engine Design

**Class:** Design (Intent Authority)
**Status:** Current

## Purpose

The Case Flow Engine exists so that a case's lifecycle has exactly one owner.

A case moves through stages while an Investigation Team works it, while a safety verdict may stop it, and while an Operator may need to intervene. Every one of those is a legitimate reason for the state to change. None of them is a good reason for the platform to disagree with itself about what state a case is in.

The Engine is that single authority. It never reasons, selects a tool, or calls a model. It validates and it persists.

## Objectives

- Own every case status transition, with no second writer anywhere in the platform.
- Make an invalid transition impossible rather than merely discouraged.
- Keep lifecycle rules inspectable: the permitted edges are data, not emergent behaviour.
- Own persistence for case data and the stores that hang off it, so persistence stays out of the orchestration layer.
- Fail loudly on a state the platform does not allow, rather than accepting an approximation.

## Design philosophy

- **The engine decides; the workflow asks.** Any component that wants a case to change state requests it. The engine is the one that decides whether that request is legal.
- **State transitions are a contract, not a suggestion.** A rejected transition is a defect in the caller, and the failure must surface at the boundary rather than being repaired silently.
- **Deterministic by construction.** Given a state and a target, the answer is fixed. There is no reasoning step that could produce a different answer on a different day.
- **Persistence is a capability, adoption is separate.** A store may be implemented and correct while the workflow does not yet call it. That gap is a known integration boundary, not evidence the store is unused.
- **Unwired code in an actively built system is intent.** Absence of callers is never, by itself, evidence that something is dead.
- **No disconnected mode.** If the platform cannot reach its data, it cannot run. There is no degraded mode that pretends otherwise.

## Architectural constraints

- The Engine owns the case status vocabulary. It is the only writer of case status, and no agent, workflow, or host may change status outside it.
- The Engine does not reason, plan, or invoke a model.
- Persistence belongs to the Engine's own project; entity and database types do not appear in the orchestration layer.
- The Engine depends on the contracts, never the reverse.
- Status values are a closed set. Adding one is a deliberate change to the vocabulary, not a local convenience.

## Success criteria

- No component can set a case status without a validated transition.
- An illegal transition is reported as an error at the boundary it was requested from.
- A case is always in a state the vocabulary defines, even after an interrupted run.
- Persistence capability and workflow adoption can be assessed separately, without mistaking one for the other.

## Non-functional requirements

- Transition validation is atomic with the state change it authorizes.
- A repeated registration of the Engine's services is idempotent; it replaces rather than duplicates.
- Interrupted runs resume against the last valid persisted state; the Engine never advances a case to compensate for work that did not happen.
- Concurrent attempts to change one case are resolved deterministically, never by silent last-write-wins.

## Long-term direction

The vocabulary is expected to stay small. Growth pressure should be met by deriving meaning from existing states — for example, urgency is derived from lifecycle state rather than added to it. Reopening a closed case remains a deliberate impossibility until a requirement for it is established.
