# Safety Engine Protocol

**Class:** Protocol (Invariant Authority)
**Status:** Current

This document states behaviour that must remain true regardless of implementation. Implementation is the authority for how these invariants are achieved; this document is the authority for the invariants themselves.

## Screening invariants

1. **One screen.** Every message is screened exactly once on the way into processing.
2. **No bypass.** No route from any entry point to a model exists that does not cross the Safety Gate.
3. **Deterministic verdict.** For the same message, policy, and rule set, the verdict is identical.
4. **No model decides safety.** A model may inform a review outcome; it never substitutes for the gate.
5. **Cancellation propagates.** Screening never converts cancellation into a verdict.

## Verdict semantics

Every rule returns one of three actions — Allow, Warn, or Block — with a severity, a score, and a reason.

- A verdict is **blocked** when any rule blocks.
- A verdict is **warned** when no rule blocks and at least one warns.
- A verdict is **allowed** when no rule blocks or warns.
- Severity reported on the verdict is the highest severity among contributing rules.
- Score reported on the verdict is the sum of contributing rule scores.
- Indicators from every contributing rule are merged, not replaced.

## Routing invariants

- **Allowed** messages continue to normal processing.
- **Blocked** messages produce an operator-facing refusal and never reach a model.
- **Warned** messages escalate to review when severity is High or Critical regardless of score, or when the score meets the escalation threshold.
- A review outcome of blocked is a block. A review outcome of allowed permits continuation.
- A warned message below every escalation condition continues, carrying its warning forward.

Anything that is not explicitly allowed is blocked or escalated.

## Failure invariants

1. **Rule exceptions block** by default. A rule that throws has not approved anything.
2. **Review failure blocks** by default.
3. **Gate failure halts the step** and surfaces a notice. A halt is never an approval, and no caller may read it as one.
4. **Missing or ambiguous verdicts are disallowed.**
5. **A failing rule never fails open**, and a failure never prevents the gate from handling the next message.

## Recording invariants

- Every verdict is stamped onto the message so downstream steps act on the decision rather than re-deriving it.
- The stamped verdict distinguishes the final action unambiguously; the explicit-allow signal is affirmative, and anything other than that affirmative value is treated as not allowed.
- A blocked message yields an operator-visible refusal and, where a case exists, informs a Blocked status through the Case Flow Engine.
- A refusal that produces no case must still leave a durable record.

## Extension contract

- Rules are supplied as a collection; when the host supplies any, that collection is the complete rule set and the platform defaults are not mixed in.
- A rule must be deterministic for its input, honour cancellation, and return a typed result rather than throwing to signal a verdict.
- Rules are evaluated in a defined order, and short-circuiting on the first block is a policy choice owned by the host.
