# Safety Engine Design

**Class:** Design (Intent Authority)
**Status:** Current

## Purpose

Every inbound message is screened before it may reach a model, a case, or any downstream processing. The Safety Gate is the platform's answer to a single question: should this input be acted upon at all?

The Safety Engine exists so that answer is produced consistently, deterministically, and in one place — not by whichever step happens to handle the message first.

## Objectives

- Provide exactly one screening point in the pipeline.
- Make a verdict that downstream steps can act on without re-evaluating anything.
- Keep screening deterministic and inspectable: no model decides whether a message is safe.
- Allow the host to tune policy and extend the rule set without changing the pipeline.
- Survive a failing rule without failing open.

## Design philosophy

- **Fail closed.** Anything not explicitly cleared is blocked or escalated. A missing, ambiguous, or broken verdict is never an approval.
- **Deterministic before probabilistic.** Rules are concrete checks. Where judgement is genuinely required, it is routed to a review step whose output is still only allowed or blocked — never a third outcome that leaves the decision open.
- **The rule set is a platform policy, not a model provider filter.** It describes what this platform refuses to work on, independent of which model is configured.
- **Blocking is recorded, not merely announced.** A refusal that leaves no trace is not a decision the platform can defend later.

## Architectural constraints

- Provenance is established before screening; quarantined input never reaches a rule.
- The Safety Gate is a chokepoint. No route from any entry point to any model may avoid it.
- The Case Flow Engine remains the only owner of Case Status. Safety may inform a status decision; it never writes status itself.
- Safety never creates a case. If a verdict needs to be attached to a case, the case must already exist.
- Screening failures must not take the pipeline down; the gate must remain available for the next message.

## Success criteria

- No message reaches a model without a recorded verdict.
- The same input and the same policy produce the same verdict.
- A blocked message always leaves an operator-visible outcome and a durable record.
- A new rule can be added without touching the pipeline shape.

## Non-functional requirements

- Screening completes within the pipeline's step budget and honours cancellation.
- Verdicts are attributable: the reason, weight, and contributing rules are recoverable.
- The gate's behaviour is stable across restarts and identical under load.

## Long-term direction

The rule set is expected to evolve continuously as the threat surface changes. The Gate's shape — one screen, one verdict, one record — is not expected to change. Review of borderline input stays a step inside the Gate rather than becoming a second pipeline.
