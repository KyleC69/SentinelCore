# Orchestration Component Design

## Scope

`SentinelCore.Orchestrations` owns runtime coordination after an entry host supplies a `ChatMessage`. It is responsible for:

- creating provider-backed agents;
- composing MAF workflows;
- routing operator input;
- applying provenance/safety gates;
- exposing workflow output and diagnostics;
- managing MCP/local tools and bounded execution.

It does not own the case state machine or the EF persistence schema.

## Main abstractions

| Type | Role |
| --- | --- |
| `IOrchestrationControl` | Public host-facing entry point |
| `IOrchestrationFactory` | Selects an orchestration from `OrchestrationType` |
| `IOrchestration` | Lifecycle contract: initialization plus streaming execution |
| `WorkflowBase` | Shared time budgets and event-processing utilities |
| `TheCoreWorkflow` | Current default workflow |
| `InvestigationWorkflow` | Alternate single-case investigation pipeline seam |
| `EvidenceGatheringSubWorkflowBuilder` | Builds the Magentic evidence-gathering sub-workflow used by The Core |

`OrchestrationControl` resolves the configured implementation once and delegates initialization and execution to it. `OrchestrationType` currently contains only `TheCore`; the factory resolves `TheCore` and falls back to `TheCoreWorkflow` for any other value. `InvestigationWorkflow` exists as a separate pipeline (it wires a `QualityControl` executor after its evidence team) but is not reachable from the orchestration type selection today.

## The Core workflow

### Initialization

`TheCoreWorkflow.InitializeAsync` is idempotent. Initialization is serialized, has a five-minute budget, and constructs:

- The Core direct-answer agent (with a persistent session)
- Classifier agent
- Manager
- Evidence collector
- Adversarial analyst
- Researcher (built from the Worker preset)
- Case report author (built from the Aggregator preset)
- parent workflow graph and Magentic sub-workflow (built by `EvidenceGatheringSubWorkflowBuilder`)

Missing model profiles fail agent construction rather than silently using another tier. `SafetyExecutor` builds the Safety Agent (Safety preset) on demand when a qualifying warning needs review.

### Current graph

```mermaid
flowchart LR
    PG["ProvenanceGateExecutor"] --> SG["SecurityGate"]
    SG --> SE["SafetyExecutor"]
    SE --> CTR["ChatTypeRouterExecutor"]
    CTR -->|Chat| DA["DirectAnswerExecutor"]
    CTR -->|Investigation| NC["NewCaseExecutor"]
    NC --> SC["SignalClassifierExecutor"]
    SC --> SW["SubWorkflowExecutor"]
    SW --> PR["PersistReportExecutor"]
    PR --> CSR["CaseStatusRouterExecutor"]
```

Current wiring facts:

- **Safety runs before routing.** `SafetyExecutor` screens between the integrity gate and the chat-type router. A blocked message yields an operator-visible refusal and dead-ends; a qualifying allowed warning is reviewed inline by the Safety Agent; allowed messages carry the canonical safety metadata onward.
- **Case creation is the first investigation step.** `NewCaseExecutor` creates the case through `ICaseFlowEngine` so a case exists before classification and team work begin.
- **The case id travels through shared state.** `NewCaseExecutor` writes `WorkFlowStateKeys.CASE_ID` after creating the case, `SignalClassifierExecutor` reads it to bind the objective, and `PersistReportExecutor` treats the run's shared-state id as authoritative over any model-authored field and reports a mismatch instead of trusting it.
- **Persistence precedes status routing.** `PersistReportExecutor` records the case report through `ICaseFile`, and only then does `CaseStatusRouterExecutor` map the stamped safety metadata to a case status and advance the case via `ICaseFlowEngine` (`Blocked`, `Escalated`, `AwaitingInput`, or a no-op when no case is present).
- The chat branch goes directly from `ChatTypeRouterExecutor` to `DirectAnswerExecutor`; it never creates a case.
- `WhiteListExecutor` and `PatternCheckExecutor` are registered by the executor factory but are not wired into this graph; suppression of operator-whitelisted signals is therefore not reachable in the current routing path.

Only `ChatMessage` values that satisfy a conditional edge proceed. A provenance failure, unknown chat type, blocked safety result, or null route result dead-ends the graph.

### Investigation team

The investigation branch runs inside `SubWorkflowExecutor`, which owns the sub-run built by `EvidenceGatheringSubWorkflowBuilder` — a `MagenticWorkflowBuilder` with:

- manager as coordinator;
- evidence collector, researcher, adversarial analyst, and report writer as participants;
- plan signoff disabled;
- prompt overrides for ledger/final-answer behavior;
- 15-round, 3-reset, 2-stall limits.

The sub-run's terminal output is the Magentic orchestrator's final answer, captured by `SubWorkflowExecutor` and handed to the parent as the serialized objective carrying the case report. Agent operations are therefore bounded, but report generation and tool activity still depend on providers and connected MCP servers.

## Executor design


Executor responsibilities include:

| Executor | Responsibility |
| --- | --- |
| `ProvenanceGateExecutor` | Entry validation and quarantine |
| `SecurityGate` | Non-consuming provenance re-check before routing |
| `SafetyExecutor` | Evaluate rules, stamp canonical safety metadata, hand borderline warnings to the Safety Agent, and yield blocked responses |
| `ChatTypeRouterExecutor` | Deterministic Chat/Investigation routing from the host-stamped chat type |
| `NewCaseExecutor` | Create the case through `ICaseFlowEngine` and write the case id to shared state |
| `SignalClassifierExecutor` | Read the run's case id, classify the signal, and produce the `InvestigationObjective` |
| `WhiteListExecutor` | Registered but not currently wired into the graph; would suppress benign investigation signals and audit hits |
| `PatternCheckExecutor` | Registered but not currently wired into the graph; pattern-memory extension point |
| `SubWorkflowExecutor` | Run the bounded Magentic investigation team and capture its terminal report |
| `PersistReportExecutor` | Persist the final case report through `ICaseFile` |
| `CaseStatusRouterExecutor` | Map stamped safety metadata to a case status and advance the case via `ICaseFlowEngine` |
| `DirectAnswerExecutor` | Invoke the Core agent for Chat mode |
| `QualityControl` | InvestigationWorkflow seam: reviews the produced objective through a reviewer agent and the CFE |


## Workflow state

`WorkFlowStateKeys` and MAF shared state transport run-local values:

- the original or validated prompt;
- the case id created for an investigation;
- workflow-specific routing/progress values.

State is retrieved by concrete executors instead of being encoded as a model response. Shared workflow state is not durable; the CFE owns persistent case data.

## Time and cancellation contracts

`WorkflowBase` reads its limits from `OrchestrationOptions`, supplied by the host configuration. Current defaults:

| Operation | Default |
| --- | ---: |
| Agent initialization | 5 minutes |
| Individual agent call (including classification) | 5 minutes |
| Classification step | 10 minutes |
| Whole streaming run | 18 minutes |
| Magentic sub-workflow | 18 minutes |
| Run startup | 2 minutes |
| Run shutdown/disposal | 30 seconds |

The app links per-request cancellation to an application shutdown token. Cooperative cancellation is propagated rather than converted to success.

## Output and observability

`TheCoreWorkflow` returns an `IAsyncEnumerable<WorkflowEvent>`. `CoreChatViewModel` processes each event through `WorkflowEventProcessor`.

- `AgentResponseUpdateEvent` chunks are buffered for diagnostics and not rendered as chat fragments.
- Lifecycle/error/warning events are reported through `ISystemReporter`.
- `WorkflowOutputEvent` is rendered in the UI.
- Reporter events can update the status area without creating chat responses.

### Event types and what they carry

The table below is the authority for which event type is responsible for what output type. It
describes the events `TheCoreWorkflow` and the sub-workflow runs surface to `WorkflowEventProcessor`.

| Event type | What it carries | Processor treatment |
| --- | --- | --- |
| `WorkflowOutputEvent` (untagged, terminal) | The Magentic orchestrator's final answer, captured by `SubWorkflowExecutor` and yielded as the serialized objective carrying the case report; executor output from executors registered with `WithOutputFrom` | Rendered under the `GROUP WORKFLOW FINAL REPORT` header when it carries the case report; other payloads render generically and are returned for UI display |
| `WorkflowOutputEvent` tagged `OutputTag.Intermediate` | Non-agent payloads yielded by executors designated via `WithIntermediateOutputFrom` | Progress only; never the final report |
| `AgentResponseUpdateEvent` / `AgentResponseEvent` | Participant agent hosts' streaming chunks | Emitted unconditionally; chunks are buffered for diagnostics and are never the final report |
| `MagenticPlanCreatedEvent`, `MagenticReplannedEvent`, `MagenticProgressLedgerUpdatedEvent` | Manager plan and progress-ledger state | Formatted as orchestrator progress markers |
| `WorkflowErrorEvent`, `ExecutorFailedEvent`, `SubworkflowErrorEvent` | Run/executor/sub-run failures with exception detail | Reported as errors |
| `WorkflowWarningEvent`, `SubworkflowWarningEvent` | Manager progress-ledger parse failures, invalid next speaker, sub-run warnings | Reported as warnings |
| `RequestInfoEvent` | Human-in-the-loop request; halt requests (`RequestHaltEvent`, matched by type name) | Reported as warning; the executors do not respond to requests |

The Magentic final report is never a participant's output. The sub-run's terminal untagged
`List<ChatMessage>` is captured by `SubWorkflowExecutor` and yielded to the parent workflow, which
takes the header path above.

The workflow builder is connected to `SentinelCoreDiagnostics.SharedActivitySource`. Agent and workflow spans can be exported by the host's OpenTelemetry provider.

## Known gaps

- `CaseStatusRouterExecutor` runs only after report persistence; a case whose run dies earlier keeps the status of its last valid transition.
- `PatternCheckExecutor` is registered but not wired into the graph; pattern memory does not influence an investigation today.
- `WhiteListExecutor` is registered but not wired into the graph, and the whitelist store's match and retrieval methods are unimplemented seams.
- `InvestigationWorkflow` exists as a seam but is not selectable through `OrchestrationType`.

## Removed / renamed executors

The following were removed, renamed, or reassigned during recent rewrites:

- `SafetyReviewExecutor` — removed. Borderline warnings are reviewed inline by `SafetyExecutor` using the Safety Agent; blocked responses and status routing replace the old review notice.
- `NewCaseExecutor` — reinstated; case creation is the first step of the investigation branch, before classification.
- `PersistEvidence` — renamed to `PersistReport`, which persists through `ICaseFile`.
- `CustomGroupWorkflow` — replaced by the `InvestigationWorkflow` seam.
- `SentinelChatClientFactory` — replaced by `ModelProviderFactory` behind `IChatClientFactory`.
- `SignalWhitelistHit`/`SignalWhitelistEntry` — removed from the contracts; whitelist storage is now `SignalWhitelistEntity` with hit statistics recorded on the entry.

When wiring a new executor, declare the payload type with `[SendsMessage]` and each yielded type with
`[YieldsOutput]`, send accepted input once from the handler with `SendMessageAsync`, yield
operator-facing notices with `YieldOutputAsync`, register the executor once, add all graph edges
(typed where the payload is more specific than `ChatMessage`), and register it with `WithOutputFrom`
when it may yield operator output. A rejected input must never be sent — yield the notice instead —
and cancellation must propagate.

## Change table

| Version | Date | Author | Change summary |
| ------- | ---- | ------ | -------------- |
| 1.0.0 | unknown | KyleC69 | Initial version |
| 1.1.0 | unknown | KyleC69 | Rebuilt the current graph (safety before routing, case creation in NewCaseExecutor, persistence before status routing); documented registration-without-wiring for the whitelist and pattern executors; updated budgets to OrchestrationOptions defaults, removed stale MAF 1.28.0 feature-flag notes, and refreshed the removed/renamed executor record |
