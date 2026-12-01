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
    P["Provenance gate"] --> S["Safety"]
    S -->|approved| W["Whitelist"]
    S -->|review / no verdict| SR["Safety review"] --> E["Escalated"]
    W -->|not suppressed| PM["Pattern check"]
    PM --> SG["Model-boundary integrity"]
    SG --> R["Chat-type router"]
    R -->|Chat| D["Direct answer"]
    R -->|Investigation| C["Create case"]
    C --> X["Generate investigation objective"]
    X --> T["Magentic investigation team"]
    T --> PE["Persist evidence pass-through"]
```

Only `ChatMessage` values that satisfy a conditional edge proceed. A provenance failure, whitelist match, unknown chat type, or null route result dead-ends.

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

Executors form the graph's deterministic boundary. MAF handler returns move values inside the graph; only `YieldOutputAsync` values surface as user-visible `WorkflowOutputEvent` values. Every current output-producing executor declares `YieldsOutput` and uses an explicit-yields policy where appropriate.

Executor responsibilities include:

| Executor | Responsibility |
| --- | --- |
| `ProvenanceGateExecutor` | Entry validation and quarantine |
| `SafetyExecutor` | Evaluate rules and stamp verdict metadata |
| `WhiteListExecutor` | Suppress benign investigation signals and audit hits |
| `PatternCheckExecutor` | Pattern-memory extension point; currently pass-through |
| `SecurityGate` | Non-consuming provenance re-check |
| `ChatTypeRouterExecutor` | Deterministic Chat/Investigation routing |
| `NewCaseExecutor` | Create an Open case and publish its id |
| `SignalClassifierExecutor` | Ask the classifier for an `InvestigationObjective` |
| `SubWorkflowExecutor` | Run the bounded Magentic investigation team |
| `PersistEvidence` | Intended evidence persistence seam; currently pass-through |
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
| Classification | 10 minutes (declared) |
| Individual agent call | 5 minutes |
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

The workflow builder is connected to `SentinelCoreDiagnostics.SharedActivitySource`. Agent and workflow spans can be exported by the host's OpenTelemetry provider.

## Known gaps

- The safety-review executor does not yet perform review and currently forwards the message.
- `PersistEvidence` does not invoke `IEvidenceStore`.
- `CaseUpdateExecutor` throws `NotImplementedException`.
- Several lifecycle executors exist but are not connected to the active graph.
- `PatternCheckExecutor` does not search pattern memory.
- `CustomGroupWorkflow` is a registration/factory seam; the current UI selects `TheCore`.

When wiring a new executor, declare accepted/yielded types, register it once, add all graph edges, register it with `WithOutputFrom` when it may yield operator output, and preserve cancellation/fail-closed behavior.

