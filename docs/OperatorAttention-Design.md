# Operator Attention Design

**Class:** Design (Intent Authority)
**Status:** Design only — not implemented

## Purpose

The case lifecycle already distinguishes what a human must do: input is needed, a decision is required, a serious condition demands immediate attention, a safety rule stopped the case. That distinction is understood by the platform and invisible to the Operator.

The Operator Attention component exists so that a case needing a human reaches that human, and so the record shows who answered and what they decided.

## Objectives

- Make a case that needs a human reach that human without being searched for.
- Make the urgency of that need legible at a glance, without becoming background noise.
- Make every response attributable and durable.
- Make the record of a decision usable as evidence.

## Design philosophy

- **Urgency is derived, never invented.** The lifecycle already says how urgent a case is; attention reflects it. Adding urgency vocabulary would create a second, competing source of truth.
- **Hard to miss is not the same as loud.** Attention is graded: the more urgent the condition, the more of the operator's environment it may occupy. Noise is a failure, not a safeguard.
- **Seen is not handled.** Acknowledgement is a decision with a reason, not a dismissal.
- **Nothing urgent may be dismissed by accident.** Anything the Operator must not miss must not be presented in a form whose default action is to dismiss it.
- **The record outlives the session.** A deferral, an acknowledgement, and a disposition are all decisions, and a decision that exists only while a window is open did not happen.

## Architectural constraints

- The Case Flow Engine remains the only owner of Case Status. Attention observes status and records dispositions; it never advances a case.
- No new case status values are introduced. Urgency is derived from existing lifecycle states and safety outcomes.
- Snoozing and acknowledgement never change case status.
- An attention item belongs to a case lineage, not to a single case generation, so it survives a case being superseded.
- Attention state is durable. In-memory tracking is not a design option.

## Success criteria

- A case that has been waiting for a human for an hour is discoverable in one place, ordered by urgency and age.
- The Operator can tell, without opening the case, why the item exists.
- Every acknowledgement and every snooze is attributable, timestamped, and explained.
- An alert raised while the application was closed is present when the application opens.

## Non-functional requirements

- Urgency is conveyed without relying on colour alone, and without motion when the operator has asked for reduced motion.
- Urgent conditions remain visible while the application is minimized.
- Forced foreground activation is reserved for the most urgent tier, happens at most once per item per escalation, and never interrupts an in-progress entry.
- Reconciliation is cheap and frequent enough that an urgent condition is not delayed by it.
- The attention surface is fully operable without a pointing device.

## Long-term direction

Delivery beyond the local machine — mail, messaging, paging, webhooks — is deliberately deferred. When it arrives it subscribes to the same durable attention state; it does not become the source of it. Assignment, rotation, and multi-approver review are equally out of scope until the single-operator model is proven.
