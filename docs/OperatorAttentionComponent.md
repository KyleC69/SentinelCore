# Operator Attention Component Design

**Status:** design only. No part of this component — Attention Items, disposition tracking, snooze budgets, the Hot Sheet, reconciliation polling, or the presentation policy — is implemented. The case status vocabulary it reads is implemented and is a do-not-modify source of truth.

## Objective

The lifecycle already distinguishes what a human must do: **Awaiting Input**, **Escalated**, **Alerted**, **Blocked**. Nothing carries that distinction to the Operator. It surfaces as a count in a status summary that refreshes on navigation, holds no identity, cannot say why or for how long, and loses anything raised while the application was closed.

This component makes the distinction durable, attributable, and hard to miss without becoming noise.

## Attention Item

An Attention Item is durable domain state, not a notification:

| Field | Purpose |
| --- | --- |
| Identity, Case, lineage root | What the item is about, and which thread it belongs to. |
| Source | Where it came from: safety verdict, case status, executor fault, or workflow halt. |
| Urgency tier | Derived, never stored as a new status. |
| Reason code and summary | The "why now", in one line. |
| Evidence reference | The Signal excerpt, verdict, score, failing rule, or fault detail. |
| Acknowledgement | Operator identity and timestamp. |
| Disposition | Working it, needs help, or false positive, with a note. |
| Snooze history and remaining budget | Every deferral, with reason and duration. |
| SLA deadline, escalation level, delivery attempts | Proof that urgency was raised, and how far. |
| Dedup key | Coalesces repeated raises for one Case and reason into one item. |

## Urgency derivation

| Tier | Derived from | Behaviour |
| --- | --- | --- |
| Immediate | `Alerted`, `Blocked`, imminent failure, security condition | App-wide presence, OS presence, eligible for foreground activation, no silent dismissal. |
| ActionRequired | `Escalated` | Counter-level presence, Hot Sheet priority, snooze budget applies. |
| Informational | Everything else that was raised | Hot Sheet only. |

Urgency is derived from **Case Status** plus safety metadata. No value is added to the case status vocabulary: `CaseStatus` is a do-not-modify source of truth, and the **Case Flow Engine** remains its only writer.

## Disposition

- Acknowledgement requires a disposition. "Seen" must never be recorded as "handled".
- Acknowledgement is attributable and timestamped.
- Acknowledgement never changes Case Status. Snoozing never changes Case Status.
- An item closes only on a status change or a recorded disposition. There is no timeout-to-clear.
- The disposition history is append-only and persisted, because on a forensic platform the disposition record is evidence.

## Snooze

Snooze is a persisted budget, not a mode:

- Each tier permits a fixed number of snoozes; each snooze is shorter than the previous one.
- The highest tier permits at most one short deferral.
- When the budget is exhausted the item must be acknowledged; snooze is unavailable.
- Expiry re-raises at the next higher tier and preserves the item's original age.
- No snooze may extend past the SLA deadline.
- The budget is stored, not held in memory: a restart must not restore a spent budget.

## Hot Sheet

The Hot Sheet is the single place that answers "what needs me now":

- Ordered by urgency, then by age, so the oldest unaddressed critical item is always first.
- Each row carries the evidence that justifies it, so triage does not require opening the Case first.
- Keyboard operable: acknowledge, resolve, snooze, open the Case.
- Records dispositions inline, with a note.
- Survives restart and disconnection.

## Reconciliation

Status counters are a health pulse, not the queue. Two things follow:

1. **Poll deltas, not counts.** Counts lose transitions: a Case that escalates and is cancelled between polls shows no change. Reconciliation reads cases whose update stamp is newer than a persisted watermark within the monitored set.
2. **The poll is the delivery authority.** The in-run workflow event path only observes runs in its own process, so it cannot see a status changed by another process, a restart, or a retry pushed by the headless host. Polling is the backstop that finds those; it must be frequent enough that a Critical alert does not wait for it, and the event path provides the immediate notify.

## Presentation

- **Flash in bursts.** Three to five cycles, then settle into a steady high-contrast border until acknowledged. Re-burst on snooze expiry and escalation. Permanent flashing becomes wallpaper.
- **Respect the platform.** Honour reduced-motion settings; encode urgency in shape and text as well as colour; announce changes to assistive technology.
- **Counter-level and app-level are different tiers.** Counter flash for `Escalated` and `Blocked`; app-wide border plus OS presence for `Alerted`.
- **OS presence.** Taskbar flash and a tray badge that persists until acknowledgement, because an app-wide border cannot render while minimized.
- **Foreground activation is Critical only**, deduplicated per item and escalation level, never re-stolen on each poll tick. Prefer visible-without-activating (`SW_SHOWNOACTIVATE` plus topmost and taskbar flash) so an operator does not lose a keystroke mid-entry. A modal dialog on the UI thread can block acknowledgement of the alert it announces, so it is not the delivery mechanism.
- **No toast** for anything the operator must not miss: a dismissal-by-default affordance is an instruction to dismiss.

## Counters

- Remain, as a quick health pulse, and shrink once the Hot Sheet carries the work.
- Each links into the case list filtered by a **group descriptor**, not a single status, because a meaningful group can span several statuses.
- The link passes a filter through the existing navigation parameter channel; the case list must not silently discard it.

## Persistence and boundaries

- Attention Items, dispositions, snooze history, and the reconciliation watermark are persisted.
- Attention state does not live in the Case aggregate: a Case is superseded, not mutated, so attention state must survive the successor transition and point at the lineage root.
- The Case Flow Engine owns Case Status. This component observes it and records dispositions; it never advances a Case.

## Out of scope

- A first-class notification service and any out-of-app channel (email, SMS, paging, webhook).
- Output safety and response sanitization.
- Multi-approver review, assignment rotation, and arbitrary approval queues.
