# SentinelCore Solution Architecture

## Purpose

SentinelCore is a Windows desktop application for evidence-oriented investigations. A WPF operator host submits a signed `ChatMessage` known as a signal; the orchestration layer validates it, applies safety controls, and routes it to either a direct chat answer or an investigation, streaming visible workflow output back to the host. Investigation records are owned by the Case Flow Engine (CFE).

The architecture is intentionally layered, and the current executable composition root is the WPF application.

```mermaid
flowchart TB
    UI["SentinelCore.UI<br/>WPF composition root"]
    ORCH["SentinelCore.Orchestrations<br/>MAF workflows, agents, tools"]
    CFE["SentinelCore.CaseFlowEngine<br/>case lifecycle and SQL persistence"]
    SEC["SentinelCore.Security<br/>provenance, replay detection, quarantine"]
    SAFETY["SentinelCore.Safety<br/>safety rule engine"]
    CONTRACTS["SentinelCore.Contracts<br/>DTOs, interfaces, settings, events"]
    PROVIDERS["Model providers / MCP servers"]
    SQL["SQL Server"]
    RKB["Remote knowledge base (SQL Server)"]

    UI --> ORCH
    UI --> CFE
    UI --> RKB
    ORCH --> CFE
    ORCH --> SEC
    ORCH --> SAFETY
    CFE --> CONTRACTS
    ORCH --> CONTRACTS
    SEC --> CONTRACTS
    SAFETY --> CONTRACTS
    RKB --> CONTRACTS
    UI --> CONTRACTS
    ORCH <--> PROVIDERS
    CFE <--> SQL
    UI <--> RKB
```

## Project responsibilities

| Project | Implemented responsibility | Dependency direction |
| --- | --- | --- |
| `SentinelCore.Contracts` | Shared case DTOs, settings, model profiles, events, and persistence/MCP abstractions | No project references; lowest-level shared vocabulary |
| `SentinelCore.CaseFlowEngine` | EF Core persistence, the `ICaseFile` case-file abstraction, and the deterministic case lifecycle facade | Depends on Contracts |
| `SentinelCore.Security` | HMAC stamps, fixed source registry, timestamp/replay validation, and quarantine | Standalone; does not depend on another SentinelCore project |
| `SentinelCore.Safety` | The deterministic safety rule engine behind the Safety Gate | Depends on Contracts |
| `SentinelCore.RemoteKb` | Remote knowledge-base schema and stores | Depends on Contracts |
| `SentinelCore.Orchestrations` | WPF-independent orchestration, agents, MAF workflows, RAG, MCP, and DI registration | Depends on Contracts, CFE, Security, and Safety |
| `SentinelCore.UI` | WPF composition root, navigation, views/view-models, persisted model configuration, and operator interaction | Depends on Contracts, CFE, RemoteKb, and Orchestrations |

The corresponding project declarations are in `projects/*/*.csproj`.

## Composition

The application starts in `projects/SentinelCore.UI/App.xaml.cs`.

1. Validate `SENTINEL_CORE` and `REMOTEKB`.
2. Build host configuration, which includes `%LOCALAPPDATA%\SentinelCore\runtime-settings.json`.
3. Call `AddSentinelCore(IConfiguration)` to register the platform **and the Case Flow Engine**: orchestration, agents, events, safety, RAG, MCP, local tools, security, plus the EF-backed case subsystem (context factory, `ICaseFile`, and `ICaseFlowEngine`).
4. Call `AddRemoteKb(...)` so the host owns the remote knowledge-base seam and brings its schema up before any work starts.
5. Call `AddSentinelCoreUi()` to register WPF services, view-models, views, and navigation mappings.
6. Build and start the generic host, load/start registered MCP servers, show `MainWindow`, and initialize the selected orchestration.

`AddSentinelCore(IConfiguration)` in `SentinelCoreServiceExtensions` is the single public registration entry point for the library, and it is complete by itself: a host that calls only `AddSentinelCore` has a resolvable service graph.

The Case Flow Engine's registration lives in the CFE project (`CaseFlowEngineBuilderExtensions`) rather than in `AddSentinelCore`, because the CFE owns its own EF model, context factory, and store implementations. `AddSentinelCore` reads the `SENTINEL_CORE` connection string from the environment, passes it to the CFE registration, and throws if the variable is missing or blank — the seam stays with its owner while the dependency stays explicit. Connection strings are environment material and are never persisted to settings.

## Primary runtime flow

A `ChatMessage` enters the workflow at `ProvenanceGateExecutor` and either reaches a model or stops dead:

1. **Provenance gate.** `ProvenanceGateExecutor` performs the consuming provenance validation and quarantine.
2. **Integrity re-check.** `SecurityGate` performs a non-consuming integrity re-check before routing/model use.
3. **Safety screening.** `SafetyExecutor` runs the deterministic rule engine. A blocked message yields an operator-visible refusal and dead-ends; a qualifying allowed warning is handed to the Safety Agent for review; allowed messages are stamped with canonical safety metadata and continue.
4. **Routing.** `ChatTypeRouterExecutor` reads the host-stamped chat type. `CoreChatViewModel` stamps `ChatType.Chat` or `ChatType.Investigation`; a missing or unknown value produces no route and cannot be guessed by a model.
5. **Chat branch.** The message goes to `DirectAnswerExecutor`, which invokes The Core agent over its persistent session and yields the answer.
6. **Investigation branch.** `NewCaseExecutor` creates the case through `ICaseFlowEngine` and writes the case id to shared workflow state, `SignalClassifierExecutor` reads that id and classifies the signal into an `InvestigationObjective`, and `SubWorkflowExecutor` runs the bounded Magentic investigation team.
7. **Report persistence.** `PersistReportExecutor` resolves the run's case id from shared state and records the case report through `ICaseFile`.
8. **Status routing.** `CaseStatusRouterExecutor` maps the stamped safety metadata to a case status and advances the case via `ICaseFlowEngine` (no-op when no case is present).

A provenance failure, a blocked safety verdict, or a null route result dead-ends the graph at that point. Only messages that satisfy a conditional edge proceed.

### Whitelist and pattern check

`WhiteListExecutor` and `PatternCheckExecutor` exist and are registered, but neither is wired into the connected `TheCoreWorkflow` graph today, and the whitelist store's matching method is still an unimplemented seam. Suppression of operator-whitelisted signals is therefore not active in the current routing path.

## State ownership

The CFE is the only public owner of case status transitions. Agents and workflows do not update `Case` status directly. The CFE validates each transition against a fixed map and persists through short-lived EF contexts created by `IDbContextFactory<SentinelCoreDBContext>`.

Workflow-shared state is a separate, run-scoped mechanism. It carries values such as the original prompt and case id through MAF executors. It is not a replacement for durable case storage.


## Agent architecture

Agent construction is centralized in `SentinelAgentFactory`.

- `AgentPresetDefinition` defines role identity, model-card binding alias, instructions, tool groups, and optional context features; ten presets are defined.
- `ModelResolver` resolves each preset's own card or the card bound by the preset's alias; an unconfigured preset resolves to nothing — a gate condition, never a fallback. The embedding card is a single platform card.
- `ModelProviderFactory` (behind `IChatClientFactory`) creates the provider-specific `IChatClient` and embedding generator per model card.
- Tools are resolved from a merged local/MCP catalog and fixed to the agent at construction.
- The Manager preset has no tools by invariant.
- The Magentic investigation team is bounded by 15 rounds, 3 resets, and 2 stalls; its terminal output is the orchestrator's final answer rather than a participant's response.

See [OrchestrationComponent.md](OrchestrationComponent.md) and [ToolingComponent.md](ToolingComponent.md).


## Persistence and external state

| State | Current store |
| --- | --- |
| Cases, signals, evidence, remediations, pattern memory, whitelist entries, case reports, contradictions, supporting correlations, artifacts | SQL Server through EF Core |
| Runtime settings document | `%LOCALAPPDATA%\SentinelCore\runtime-settings.json` |
| Model configuration | `%LOCALAPPDATA%\SentinelCore\model-configuration.json` |
| MCP server definitions | `%APPDATA%\SentinelCore\mcp-servers.json` by default |
| Quarantine records | Common application data `%PROGRAMDATA%\SentinelCore\Quarantine` by default |
| Remote knowledge base | A second, independent SQL Server database; registered by the host through `AddRemoteKb` and schema-initialized by embedded SQL scripts at startup |
| Workflow logs / JSON log output | Host logging pipeline and Local Application Data paths where configured |

## Observability

`SystemReporter` aggregates diagnostic reports into `ILogger` and `ISentinelCoreEvents`.
OpenTelemetry tracing is configured in the UI host and applied to agent/workflow activity when enabled.

## Current implementation boundaries

The following boundaries are facts about the current codebase, reported so they are not mistaken for completed features:

- Case reports persist through `ICaseFile`; a separate durable audit-trail/history mechanism is not implemented yet.
- Whitelist storage exists (`SignalWhitelistEntity`, `WhitelistStore`), but the store's match and retrieval methods are unimplemented seams, and the executor is not wired into the graph.
- `PatternCheckExecutor` exists but is not wired into the graph; pattern recall does not influence an investigation today.
- RAG knowledge search is in-memory keyword/fuzzy only; vector search is a placeholder.
- `InvestigationWorkflow` and its `QualityControl` executor exist as an alternate pipeline seam; the selectable orchestration is `TheCore` only.
- No complete database provisioning script and no installer/packaging exist yet.

## Change table

| Version | Date | Author | Change summary |
| ------- | ---- | ------ | -------------- |
| 1.0.0 | unknown | KyleC69 | Initial version |
| 1.1.0 | unknown | KyleC69 | Replaced the WIP runtime flow with the verified current graph (safety before routing, case creation in NewCaseExecutor, report persistence through ICaseFile, status router last); added the Safety project and RemoteKb seam; corrected MCP registry, quarantine, and runtime-settings paths; filled the implementation boundaries section |


