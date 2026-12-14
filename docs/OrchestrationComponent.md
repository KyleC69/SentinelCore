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
| `CustomGroupWorkflow` | Registered alternate orchestration seam |

`OrchestrationControl` resolves the configured implementation once and delegates initialization and execution to it. The factory currently supports `TheCore` and `CustomGroup`, with `TheCore` as the fallback.

## The Core workflow

### Initialization

`TheCoreWorkflow.InitializeAsync` is idempotent. Initialization is serialized, has a five-minute budget, and constructs:

- The Core direct-answer agent
- Classifier agent
- Safety agent
- Manager
- Evidence collector
- Adversarial analyst
- Researcher
- Final report writer
- persistent Core chat session
- parent workflow graph and Magentic sub-workflow

Missing model profiles fail agent construction rather than silently using another tier.

### Current graph

```mermaid
flowchart LR
    PG["ProvenanceGateExecutor"] --> SG["SecurityGate"]
    SG --> CTR["ChatTypeRouterExecutor"]
    CTR -->|Chat| DA["DirectAnswerExecutor"]
    CTR -->|Investigation| SC["SignalClassifierExecutor"]
    SC --> SE["SafetyExecutor"]
    SE -->|allowed| CSR["CaseStatusRouterExecutor"]
    SE -->|blocked| BY["Yield blocked response"]
    SE -->|reviewed / blocked| BY
    CSR --> SW["SubWorkflowExecutor"]
    SW --> PR["PersistReportExecutor"]
```

Key differences from the previous graph:

- `SafetyExecutor` now runs **after** case creation so the case exists before safety metadata is produced.
- `SignalClassifierExecutor` creates the case and writes `WorkFlowStateKeys.CASE_ID` to shared state.
- `SafetyExecutor` stamps the canonical safety metadata keys (`SafetyResult`, `IsAllowed`, `SafetyScore`, `SafetySeverity`).
- `CaseStatusRouterExecutor` reads those keys and advances the case to the appropriate `CaseStatus` (`Blocked`, `Escalated`, `AwaitingInput`, or no-op when no case is present).
- The chat branch goes directly from `ChatTypeRouterExecutor` to `DirectAnswerExecutor`; it never creates a case.

Only `ChatMessage` values that satisfy a conditional edge proceed. A provenance failure, whitelist match, unknown chat type, or null route result dead-ends. A blocked safety result yields a blocked-response notice and, on the investigation branch, advances the case to `Blocked`.

### Investigation team

The investigation branch is a `MagenticWorkflowBuilder` with:

- manager as coordinator;
- evidence collector, researcher, adversarial analyst, and report writer as participants;
- report writer as the designated output source;
- plan signoff disabled;
- prompt overrides for ledger/final-answer behavior;
- 15-round, 3-reset, 2-stall limits.

Agent operations are therefore bounded, but report generation and tool activity still depend on providers and connected MCP servers.

## Executor design


Executor responsibilities include:

| Executor | Responsibility |
| --- | --- |
| `ProvenanceGateExecutor` | Entry validation and quarantine |
| `SecurityGate` | Non-consuming provenance re-check before routing |
| `ChatTypeRouterExecutor` | Deterministic Chat/Investigation routing from the host-stamped chat type |
| `SignalClassifierExecutor` | Create the case, classify the signal, and produce the `InvestigationObjective` |
| `SafetyExecutor` | Evaluate rules, stamp canonical safety metadata, hand borderline warnings to `AgentPreset.SafetyAgent`, and yield blocked responses |
| `CaseStatusRouterExecutor` | Map stamped safety metadata to a case status and advance the case via `ICaseFlowEngine` |
| `WhiteListExecutor` | Suppress benign investigation signals and audit hits |
| `PatternCheckExecutor` | Pattern-memory extension point; currently pass-through |
| `SubWorkflowExecutor` | Run the bounded Magentic investigation team |
| `PersistReport` | Persist the final case report |
| `DirectAnswerExecutor` | Invoke the Core agent for Chat mode |


## Workflow state

`WorkFlowStateKeys` and MAF shared state transport run-local values:

- the original or validated prompt;
- the case id created for an investigation;
- workflow-specific routing/progress values.

State is retrieved by concrete executors instead of being encoded as a model response. Shared workflow state is not durable; the CFE owns persistent case data.

## Time and cancellation contracts

`WorkflowBase` defines common limits:

| Operation | Limit |
| --- | ---: |
| Agent initialization | 5 minutes |
| Individual agent call (including classification) | 5 minutes |
| Whole streaming run | 10 minutes |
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
| `WorkflowOutputEvent` (untagged, terminal) | The Magentic orchestrator's final answer, yielded exactly once at termination as a single-element `List<ChatMessage>`; executor egress (sent payloads and halt notices) from executors registered with `WithOutputFrom` | `ExtractGroupReport` renders any `List<ChatMessage>` payload under the `GROUP WORKFLOW FINAL REPORT` header; other payloads render generically and are returned for UI display |
| `WorkflowOutputEvent` tagged `OutputTag.Intermediate` | Non-agent payloads yielded by executors designated via `WithIntermediateOutputFrom` | Progress only; never the final report. Agent payloads ignore this designation while `Futures.EnableAgentResponseOutputTaggingAndFiltering` is `false` (the 1.28.0 default) |
| `AgentResponseUpdateEvent` / `AgentResponseEvent` | Participant agent hosts' streaming chunks under `TurnToken(true)` (`AgentResponseUpdateEvent`); aggregated per-turn response only when the host sets `EmitAgentResponseEvents` (the Magentic builder never does) | Emitted unconditionally while `Futures.EnableAgentResponseOutputTaggingAndFiltering` is `false` (the 1.28.0 default): designation neither gates nor tags them; chunks are buffered for diagnostics and are never the final report |
| `MagenticPlanCreatedEvent`, `MagenticReplannedEvent`, `MagenticProgressLedgerUpdatedEvent` | Manager plan and progress-ledger state | Formatted as orchestrator progress markers |
| `WorkflowErrorEvent`, `ExecutorFailedEvent`, `SubworkflowErrorEvent` | Run/executor/sub-run failures with exception detail | Reported as errors |
| `WorkflowWarningEvent`, `SubworkflowWarningEvent` | Manager progress-ledger parse failures, invalid next speaker, sub-run warnings | Reported as warnings |
| `RequestInfoEvent` | Human-in-the-loop request; halt requests (`RequestHaltEvent`, matched by type name) | Reported as warning; the executors do not respond to requests |

The Magentic final report is never a participant's output. `WithOutputFrom` on a participant
suppresses the framework defaults that make the orchestrator the terminal output source. Under the
1.28.0 default (`Futures.EnableAgentResponseOutputTaggingAndFiltering = false`) that designation
does not redirect or gate the participant's streaming chunks: they bypass the output filter and
surface as untagged `AgentResponseUpdateEvent`s regardless, so a designated writer yields chunk
events while the report event disappears. `SubWorkflowExecutor` therefore applies no designation, captures the
untagged terminal `List<ChatMessage>` from the sub-run, and yields it to the parent workflow, where
it takes the header path above.

The workflow builder is connected to `SentinelCoreDiagnostics.SharedActivitySource`. Agent and workflow spans can be exported by the host's OpenTelemetry provider.

## Known gaps

- `PersistReport` does not yet invoke `IEvidenceStore`; it is currently a pass-through.
- `PatternCheckExecutor` does not search pattern memory.
- `CustomGroupWorkflow` is a registration/factory seam; the current UI selects `TheCore`.

## Removed / renamed executors

The following were removed or renamed during the safety rewrite:

- `SafetyReviewExecutor` — removed. Borderline warnings are now reviewed inline by `SafetyExecutor` using `AgentPreset.SafetyAgent`; blocked responses and status routing replace the old review notice.
- `PersistEvidence` — renamed to `PersistReport`.
- `NewCaseExecutor` — removed. Case creation is now performed by `SignalClassifierExecutor` so the case exists before safety evaluation runs.

When wiring a new executor, declare the payload type with `[SendsMessage]` and each yielded type with
`[YieldsOutput]`, send accepted input once from the handler with `SendMessageAsync`, yield
operator-facing notices with `YieldOutputAsync`, register the executor once, add all graph edges
(typed where the payload is more specific than `ChatMessage`), and register it with `WithOutputFrom`
when it may yield operator output. A rejected input must never be sent — yield the notice instead —
and cancellation must propagate.
