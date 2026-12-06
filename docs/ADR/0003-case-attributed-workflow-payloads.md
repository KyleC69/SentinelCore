# ADR-0003: Case-attributed workflow payloads on the investigation path

- **Status:** Accepted
- **Date:** 2026-12-06
- **Refactor:** investigation identity thread (the severed case attribution)

## Context

The investigation path lost case identity one edge after case creation. `NewCaseExecutor` correctly
produced a typed `ClassificationRequest(Signal, CaseId)`, but `SignalClassifierExecutor` forwarded
only `handoff.Signal` to the classification service and emitted the bare `InvestigationObjective` —
an object that deliberately carries no case identity (ADR-0001: identity is owned by the Case Flow
Engine). The team's report then crossed to `PersistEvidence` as a bare `ChatMessage`. Persistence
therefore had no typed case attribution at exactly the boundary where the Case Flow Engine needs it.

Adding `CaseId` to `InvestigationObjective` was rejected on purpose: that DTO is a pure,
ADR-0001-recorded contract pinned by `InvestigationObjectiveContractTests`, and case identity was
deliberately excluded from it.

## Decision

1. **Two workflow-internal carriers, declared in Orchestrations (not Contracts):**
   - `InvestigationAssignment(int CaseId, InvestigationObjective Objective)` — the
     `SignalClassifierExecutor → SubWorkflowExecutor` edge payload.
   - `InvestigationReport(int CaseId, ChatMessage Report)` — the
     `SubWorkflowExecutor → PersistEvidence` edge payload.
   The Contracts DTOs stay untouched; attribution travels beside them, typed.

2. **Pending external requests are turn boundaries, not failures (supersedes the draft "empty
   output halts" policy).** A sub-run that ends awaiting an external response has completed turns
   that remain the investigation's evidence, so the executor reports the pause (naming the
   `RequestInfoEvent` port and request type) and continues with its report. Halt on the evidence
   path is reserved for genuine faults only. The draft halt-on-empty policy in this ADR's first
   revision is withdrawn: it conflated "team produced nothing" with "team paused at a turn
   boundary", and was caught by the executor's committed behavior pins.

3. **Errors + no output still fault.** The existing fault path (sub-run errors and no final output)
   is unchanged. An empty report with no pending requests and no errors continues (the
   `SilentLeaf` pin); only the errors+no-output combination faults.

## Consequences

**Positive**

- Case attribution survives the classifier seam in the type system; persistence receives a case id
  it can act on without recovering state from shared context.
- An unverifiable "report" (empty) is now structurally impossible on the persistence edge.
- The investigation team's input contract is unchanged: `SubWorkflowExecutor` still renders only the
  objective into the team's task message; the assignment envelope is workflow-internal.

**Negative / accepted**

- Two new payload types exist; both are internal to the Orchestration workflow surface and validated
  at build by the MAF route generator (edge type ↔ `[SendsMessage]` agreement).
- `PersistEvidence` gains a typed dependency on the carrier; its stub remains a pass-through until
  the persistence seam is implemented.

## Verification

| Test | Guards |
| --- | --- |
| `SignalClassifierExecutor_Succeeded_SendsInvestigationAssignment` | identity crosses the seam |
| `SubWorkflowExecutor_PendingRequest_ReportsPortAndDoesNotHalt` | a paused turn keeps the run alive and names the port |
| `SubWorkflowExecutor_Report_CarriesCaseId` | report attribution |
| `PersistEvidence_ContinuesWithReport` | terminal contract preserved |

## Related

- ADR-0001 — `InvestigationObjective` purity is why carriers exist rather than a DTO change
- ADR-0002 — deferral of the empty-output policy decision, executed here
- `GLOSSARY.md` — Investigation Assignment, Investigation Report
