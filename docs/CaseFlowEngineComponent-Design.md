# Case Flow Engine Design

**Class:** Design (Intent Authority)
**Status:** Awaiting  update to implementation. (Audit Trail)

## Purpose

The Case Flow Engine exists so that a case's lifecycle has exactly one owner.

A case moves through stages while in this platforms cycle. When the case completes a step in that cycle the case is advanced one level. If there as any type of error is encountered the case never advances, this keeps
the case in a known good state. This is the only time that an edit of stored data is allowed. Every aspect of the case record is owned by the engine. The case record is addative by design to provide a living history of the case.

The Engine is that single authority. It never reasons, selects a tool, or calls a model. It validates and it persists.

** UPDATE: All data stored with and managed by the Case Flow Engine is addative. An entry of any kind can only be disabled, superceeded or placed inactive, never deleted. This is to preserve the audit trail of all data activity. This is not limited to case data.
** A proper audit history data has not been implemented yet, but will be very soon.
** AGENTS: Keep this in mind when editing any data access code and take appropriate measures if possible and non breaking, to plan for the audit trail, for example by ensuring that all changes are logged with timestamps and user information. The audit trail is a requirement for all data stored in the platform.

## Objectives

- Own every case status transition, with no second writer anywhere in the platform.
- Make an invalid transition impossible rather than merely discouraged.
- Keep lifecycle rules inspectable: the permitted edges are data, not emergent behaviour.
- Own persistence for case data and the stores that hang off it, so persistence stays out of the orchestration layer.
- Fail loudly on a state the platform does not allow, rather than accepting an approximation.

## Design philosophy

- **Transition** Case status is only, status through the pipeline process, it does not reflect any internal status of the case material. This is a deliberate design to allow a case to re-enter the pipeline and recover after any failure. The case status is a reflection of the pipeline process, not the case material.


## Architectural constraints

- The Engine owns the case mechanics.
- The Engine does not reason, plan, or invoke a model.
- The Engine depends on the contracts, never the reverse.
- Status values are a closed set and indicate the state of the case within the pipeline process. ICaseFlowEngine.AdvanceCaseStatus() is responsible for advancement of the status flag. This method is called only after the case passes through the step.
- Case status had no relationship to the internal state of the case material. The case status is a reflection of the pipeline process, not the case material.
- The case is addative by design, so that the history of the case is preserved. The case is never mutated, it is always added to.

## Success criteria

- 

## Non-functional requirements

- Transition validation is atomic with the state change it authorizes.
- A repeated registration of the Engine's services is idempotent; it replaces rather than duplicates.
- Interrupted runs resume against the last valid persisted state; the Engine never advances a case to compensate for work that did not happen.
- Concurrent attempts to change one case are resolved deterministically, never by silent last-write-wins.


