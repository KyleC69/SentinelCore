# Operator Attention Protocol

**Class:** Protocol (Invariant Authority)
**Status:** Design only — not implemented

This document states behaviour that must remain true regardless of implementation.

## Urgency invariants

1. **Urgency is derived from lifecycle state and safety outcome.** It is never stored as a new case status.
2. **Three tiers exist**: immediate, action-required, informational. Their boundaries are expressed in terms of existing lifecycle states.
3. **Informational is never presented as urgent.** Escalating a tier requires a state change, not a preference.
4. **Snooze expiry and escalation re-raise at the next higher tier**, never at a lower one.

## Acknowledgement invariants

1. **Acknowledgement requires a disposition.** A bare acknowledgement is not a valid state.
2. **Acknowledgement is attributable**: operator identity and timestamp are recorded.
3. **Acknowledgement never changes case status.**
4. **Acknowledgement does not close an item.** Closure is a separate condition.
5. **An item closes only on a status change or a recorded disposition.** There is no timeout-to-clear.
6. **Acknowledgement is irreversible.** It may be superseded by a later disposition, never erased.

## Snooze invariants

1. **Snooze is a persisted budget**, not a mode or a flag. A restart does not restore a spent budget.
2. **Each use is shorter than the previous one**, within a tier.
3. **The budget is finite.** When it is exhausted, acknowledgement is the only remaining action.
4. **The most urgent tier permits at most one short deferral.**
5. **Snooze records a reason and a duration.**
6. **Snooze expiry preserves the item's original age.** Deferral never resets how long the condition has existed.
7. **Snooze never extends past the item's deadline.**
8. **Snooze never changes case status.**

## Discovery invariants

1. **Reconciliation reads changes, not totals.** A condition that arose and was withdrawn between observations must not be invisible.
2. **Reconciliation is durable across restart**: it resumes from a persisted watermark.
3. **The poll is the delivery authority.** In-run observation is an optimisation for immediacy and may not be the only path by which an urgent condition can be discovered.
4. **The surfaced queue survives restart and disconnection.**

## Presentation invariants

1. **Urgency is not conveyed by colour alone.**
2. **Motion is bounded and suppressible.** Attention-getting animation runs in a finite burst and settles into a static state; it honours the platform's reduced-motion setting.
3. **Foreground activation is reserved for the most urgent tier**, occurs at most once per item per escalation level, and must not interrupt an operator mid-entry.
4. **Urgent conditions remain perceivable while minimized.**
5. **Nothing requiring attention is presented with dismissal as its default action.**
6. **A modal surface must never block acknowledgement of the alert it announces.**

## Status and ownership invariants

1. **The Case Flow Engine is the only writer of case status.** Attention reads status; it never writes it.
2. **Attention items attach to a lineage, not a generation**, and survive a case being superseded.
3. **Disposition is evidence.** The disposition record is append-only.
