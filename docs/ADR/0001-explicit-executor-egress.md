# ADR-0001: Explicit executor egress

- **Status:** REJECTED-REVOKED
- **Date:** 2026-12-05
- **Refactor:** executor egress protocol (the classifier false-information defect)

- **Could not be verified as a defect**


## Context

Executor handlers could put a value into the graph three ways, and nothing said which was correct:

- MAF **auto-send** put a non-void handler's return value on the executor's outgoing edges.
- MAF **auto-yield** also surfaced that return value as a `WorkflowOutputEvent` (the UI).
- Handlers could call `SendMessageAsync` / `YieldOutputAsync` **explicitly**.

The output policy disabled auto-yield only, so auto-send stayed on. Two defects followed:

1. **Double dispatch.** `NewCaseExecutor` both sent an operator status line and returned the signal on one untyped edge. The classifier ran twice in a single superstep — once on `"New case created with ID: 14037."`, once on the real signal. The bogus run faulted; the real run produced a valid object the investigation team never received.
2. **Failure prose routed as work.** The envelope returned `createFallback(...)` on a fault, so the fallback text traversed the edge and became the Magentic team's task. The team spent six minutes investigating the sentence "Signal classification failed; a fallback objective was returned."

Run evidence: `WorkflowEvents_*.log` shows `SignalClassifierExecutor` invoked twice at 07:39:38.612 and 07:39:43.719, and `SubWorkflowExecutor` receiving the fallback string at 07:39:46.

The root cause is not either call site. It is that **the routing payload could not express intent**: an objective and an error notice are both `ChatMessage`.

## Decision

**The envelope performs all egress. Handlers return a `StepOutcome<T>`.**

- `StepOutcome<T>.Continue(payload, notice)` — the envelope sends exactly one payload along the typed edges and yields at most one notice.
- `StepOutcome<T>.Halt(notice)` — the envelope sends nothing and yields at most one notice.
- Null input, timeout and fault all resolve to `Halt`. A fallback is never a payload.

Supporting decisions:

1. **`ExecutorOutputPolicy.CreateExplicitEgress()` disables both** auto-send and auto-yield. The handler return value is inert.
2. **Handlers are `void`.** MAF's route generator derives the send type from `[SendsMessage]`, not from the return, so a void handler with a declared send type is both honest and warning-free.
3. **Edges are typed.** `NewCaseExecutor → SignalClassifierExecutor` carries `ClassificationRequest`; `SignalClassifierExecutor → SubWorkflowExecutor` carries `InvestigationObjective`. A status line cannot traverse either because it is neither type.
4. **Notices are text, not messages.** The envelope constructs, stamps and yields the `ChatMessage`, so a handler cannot shape operator text into a routable value.
5. **`InvestigationObjective` is a pure DTO** in `SentinelCore.Contracts.Contracts`: no EF attributes, no `System.Text.Json` attributes, `required` non-nullable strings for the required fields, `[Description]` retained for schema documentation.
6. **Required-field enforcement moves into `IObjectiveClassificationService`.** A model that omits a field yields `ClassificationOutcome.Rejected`, not a thrown `JsonException`. The service owns prompt assembly, the schema, the per-call budget, validation, and one corrective retry.

## Consequences

**Positive**

- The defect class is eliminated structurally, not patched: a handler physically cannot double-send or route a fallback.
- Classification is testable through one interface (`ClassifyAsync`) with one discriminated result, without reflection or a fake agent.
- Operator-facing text can never reach the graph, so no downstream step can be started on prose.
- The wire contract is pinned by a test rather than by an attribute that threw.

**Negative / accepted**

- Every handler was migrated; the diff is broad. It is mechanical and guarded by a protocol-invariant test.
- The handler return value is unused. It is retained only so signature churn stays small; the route generator ignores it.
- The classification service validates rather than the deserializer, so schema-optional fields are accepted at parse time and rejected at validation time. This is deliberate: validation produces an operator-readable reason instead of an exception.
- The orphan `dbo.InvestigationObjective` table is not dropped by this change. It is a separate, reviewed schema script.

## Verification

| Test | Guards |
| --- | --- |
| `ContinueOutcome_SendsExactlyOneMessage` | one outcome is one send |
| `HaltOutcome_SendsNothing` | a halt never crosses the graph |
| `HandlerFault_HaltsAndNeverSends` | a fault cannot become a routed payload |
| `CanonicalPolicy_DisablesAutoSendAndAutoYield` | a single policy owns the auto flags |
| `EveryExecutor_UsesCanonicalPolicy` | no executor re-enables implicit egress |
| `NoExecutor_SendsOnTheWorkflowContext` | egress is the envelope's |
| `EveryExecutor_IdentifierMatchesTypeName` | run history names the type |
| `InvestigationObjective_*` | wire names, required set, no persistence/JSON attributes |
| `ClassificationOutcome_CannotCarryChatMessageText` | prose cannot be read as an objective |
| `SignalClassifierExecutor_AcceptsTypedClassificationRequest` | text cannot be dispatched as work |

## Related

- `docs/design/executor-egress-contract.md` — the frozen contract this ADR records.
- `GLOSSARY.md` — Classification Request, Classification Outcome, Halt.
