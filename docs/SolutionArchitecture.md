# SentinelCore Solution Architecture

## Purpose

SentinelCore is a Windows desktop application for evidence-oriented investigations. A WPF operator host submits a signed `ChatMessage` known as a `signal`; the orchestration layer validates it, applies safety controls, selects either a chat or investigation route base on interface switch, and streams visible workflow output back to the host. Investigation records are owned by the Case Flow Engine (CFE).

The architecture is intentionally layered, but the current executable composition root is the WPF application.

```mermaid
flowchart TB
    UI["SentinelCore.UI<br/>WPF composition root"]
    ORCH["SentinelCore.Orchestrations<br/>MAF workflows, agents, tools, safety"]
    CFE["SentinelCore.CaseFlowEngine<br/>case lifecycle and SQL persistence"]
    SEC["SentinelCore.Security<br/>provenance, replay detection, quarantine"]
    CONTRACTS["SentinelCore.Contracts<br/>DTOs, interfaces, settings, events"]
    PROVIDERS["Model providers / MCP servers"]
    SQL["SQL Server"]

    UI --> ORCH
    UI --> CFE
    ORCH --> CFE
    ORCH --> SEC
    CFE --> CONTRACTS
    ORCH --> CONTRACTS
    SEC --> CONTRACTS
    UI --> CONTRACTS
    ORCH <--> PROVIDERS
    CFE <--> SQL
```

## Project responsibilities

| Project | Implemented responsibility | Dependency direction |
| --- | --- | --- |
| `SentinelCore.Contracts` | Shared case DTOs, settings, model profiles, events, and persistence/MCP abstractions | No project references; lowest-level shared vocabulary |
| `SentinelCore.CaseFlowEngine` | EF Core persistence and the deterministic case lifecycle facade | Depends on Contracts |
| `SentinelCore.Security` | HMAC stamps, fixed source registry, timestamp/replay validation, and quarantine | Standalone; does not depend on another SentinelCore project |
| `SentinelCore.Orchestrations` | WPF-independent orchestration, agents, MAF workflows, safety, RAG, MCP, and DI registration | Depends on Contracts, CFE, and Security |
| `SentinelCore.UI` | WPF composition root, navigation, views/view-models, persisted model configuration, and operator interaction | Depends on Contracts, CFE, and Orchestrations |

The corresponding project declarations are in `projects/*/*.csproj`.

## Composition

The application starts in `projects/SentinelCore.UI/App.xaml.cs`.

1. Validate `SENTINEL_CORE` and `REMOTEKB`.
2. Load model-tier profiles from `%LOCALAPPDATA%\SentinelCore\model-configuration.json`.
3. Call `AddSentinelCore(...)` to register the platform **and the Case Flow Engine**: orchestration, agents, events, safety, RAG, MCP, local tools, security, plus the EF-backed case subsystem (context factory and stores).
4. Call `AddSentinelCoreUi()` to register WPF services, view-models, views, and navigation mappings.
5. Build and start the generic host, load/start registered MCP servers, show `MainWindow`, and initialize the selected orchestration.

`AddSentinelCore` in `SentinelCoreServiceExtensions` is the single public registration entry point for the library, and it is complete by itself: a host that calls only `AddSentinelCore` has a resolvable service graph.

The Case Flow Engine's registration lives in the CFE project (`CaseFlowEngineBuilderExtensions`) rather than in `AddSentinelCore`, because the CFE owns its own EF model, context factory, and store implementations. `AddSentinelCore` calls it and passes `SentinelCoreSettings.SqlConnectionString`; the seam stays with its owner while the dependency stays explicit. `SqlConnectionString` is therefore **required** — registration throws if it is empty.

## Primary runtime flow

```mermaid
sequenceDiagram
    autonumber
    participant O as Operator<br/>CoreChatViewModel
    participant C as OrchestrationControl
    participant W as TheCoreWorkflow<br/>(MAF streaming run)
    participant P as ProvenanceGateExecutor
    participant S as SafetyExecutor
    participant X as "SafetyReview → EscalatedExecutor"
    participant F as "WhiteList → PatternCheck → SecurityGate"
    participant R as ChatTypeRouterExecutor
    participant A as DirectAnswerExecutor
    participant N as NewCaseExecutor
    participant K as SignalClassifierExecutor
    participant T as "SubWorkflowExecutor (Magentic team)"
    participant V as "PersistEvidenceExecutor (stub)"

    O->>O: stamp source and chat type, sign the nonce
    O->>C: ExecuteStreamingAsync(message, token)
    C->>W: ExecuteStreamingAsync → RunStreamingAsync
    W->>P: ChatMessage
    Note over W: run bounded by ExecutionTimeout,<br/>each agent call by AgentCallTimeout

    P->>S: validated message<br/>(null = quarantined, graph dead-ends)
    alt safety verdict is not approved
        S->>X: SafetyReviewRequired
        X-->>W: no output — branch ends silently<br/>(escalation notice not yet implemented)
    else SafetyApproved
        S->>F: approved message
        F->>R: whitelist may dead-end (null),<br/>pattern check and integrity gate always pass a message
        alt ChatType.Chat
            R->>A: RoutesTo("Chat")
            A-->>W: yielded answer
        else ChatType.Investigation
            R->>N: RoutesTo("Investigation")
            N->>K: case id published to shared state
            K->>T: investigation objective
            T->>V: evidence report
            V-->>W: yielded report (pass-through)
        end
    end

    W-->>C: async stream of WorkflowEvent
    C-->>O: workflow events
    O->>O: WorkflowEventProcessor → assistant text in chat
```

Reading the diagram:

- **Every exit is a dead-end, not an error.** A gate that rejects returns `null`, which matches no conditional edge; the run completes rather than faults. Only `OperationCanceledException` propagates out of the executor envelope.
- **Only explicitly yielded output reaches the UI.** Every executor wired into this graph is constructed with `ExecutorOutputPolicy.CreateExplicitYieldsOnly()`, so MAF's handler-return auto-yield is suppressed; only `YieldOutputAsync` calls surface. The graph must also register output sources with `WithOutputFrom`, and it does — unregistered executors would yield into nothing.
- **Deterministic routing.** `ChatTypeRouterExecutor` reads the host stamp only; a missing or unknown chat type yields a notice and halts, so no model can choose a branch.
- **Safety-flagged messages currently reach no one.** `SafetyReviewExecutor` passes the prompt through and `EscalatedExecutor` is an empty terminal sink that yields nothing, so a flagged message ends the run without a user-visible escalation notice. The diagram shows this as a silent exit because that is the implemented behavior, not the intended one.
- **Only the whitelist and the two provenance gates can dead-end.** `WhiteListExecutor`, `ProvenanceGateExecutor`, and `SecurityGate` return `null` on rejection. `PatternCheckExecutor` cannot: its fallback is `PassThroughFallback`, a message, so it always forwards something.
- **The stream is produced by the run, consumed by the host.** `WatchWorkflowStreamAsync` yields events and `CoreChatViewModel` converts them to chat text; the workflow itself never writes to the UI.

### Trust path

There are two provenance checks:

- `ProvenanceGateExecutor` consumes and validates the nonce at workflow entry.
- `SecurityGate` performs a non-consuming integrity re-check immediately before routing/model use.

Both gates quarantine failures and dead-end the graph. Safety-approved messages continue to whitelist processing; safety-rejected or unverdict messages are routed to the review branch.

### Routing

Routing is deterministic. `CoreChatViewModel` stamps `ChatType.Chat` or `ChatType.Investigation`; `ChatTypeRouterExecutor` reads that host stamp. A missing or unknown value produces no route and cannot be guessed by a model.

## State ownership

The CFE is the only public owner of case status transitions. Agents and workflows do not update `Case` status directly. The CFE validates each transition against a fixed map and persists through short-lived EF contexts created by `IDbContextFactory<SentinelCoreDBContext>`.

Workflow-shared state is a separate, run-scoped mechanism. It carries values such as the original prompt and case id through MAF executors. It is not a replacement for durable case storage.

## Agent architecture

Agent construction is centralized in `SentinelAgentFactory`.

- `AgentPresetDefinition` defines role identity, default model tier, instructions, tool groups, and optional context features.
- `ModelResolver` maps a role's tier to a `ModelProfile`.
- `SentinelChatClientFactory` creates the provider-specific `IChatClient`.
- Tools are resolved from a merged local/MCP catalog and fixed to the agent at construction.
- The Manager preset has no tools by invariant.
- The Magentic investigation team is bounded by 15 rounds, 3 resets, and 2 stalls.

See [OrchestrationComponent.md](OrchestrationComponent.md) and [ToolingComponent.md](ToolingComponent.md).

## Persistence and external state

| State | Current store |
| --- | --- |
| Cases, signals, evidence, remediations, pattern memory, whitelist entries/hits | SQL Server through EF Core |
| Model configuration | `%LOCALAPPDATA%\SentinelCore\model-configuration.json` |
| MCP server definitions | `%APPDATA%\SentinelCore\mcp-servers.json` by default |
| Quarantine records | Common application data `SentinelCore\Quarantine` by default |
| Workflow logs / JSON log output | Host logging pipeline and Local Application Data paths where configured |
| In-memory RAG index | Process memory |

## Observability

`SystemReporter` aggregates diagnostic reports into `ILogger` and `ISentinelCoreEvents`. `WorkflowEventProcessor` converts intentionally yielded workflow output into UI text; lifecycle, progress, and agent events remain on the diagnostic channel unless explicitly yielded.

OpenTelemetry tracing is configured in the UI host and applied to agent/workflow activity when enabled.

## Current implementation boundaries

- The end-to-end graph is present, but evidence persistence is currently a pass-through.
- Case status update and several termination/human-input executors are stubs or incomplete.
- Safety review is a placeholder branch.
- Pattern memory storage/search exists, but keyword search and context injection do not yet produce matches/context.
- RAG keyword/fuzzy search exists in memory, but vector search and automatic context injection are stubs.
- The UI still exposes the CFE for manual case creation and lookup outside the investigation workflow.

These boundaries are design constraints, not completed capabilities.
