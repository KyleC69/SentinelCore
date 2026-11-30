# SentinelCore Solution Architecture

## Overview

SentinelCore is a multi-agent investigation platform built around MAF workflows, MCP tools, deterministic case-flow services, and a WPF composition root. Pattern-memory storage and matching surfaces exist, but automatic learning and context injection are not complete end-to-end features.

## Solution Structure

The solution is organized into a clear, layered architecture with strict dependency rules to maintain separation of concerns and prevent architectural drift.

### Solution Folders

```text
SentinelCore.slnx
SentinelCore/
├── architecture/                         # Authoritative pattern lock
├── docs/                                 # Documentation and ADRs
└── projects/
    ├── SentinelCore.Contracts/           # Shared abstractions and contracts
    ├── SentinelCore.CaseFlowEngine/      # Case lifecycle and EF Core persistence
    ├── SentinelCore.Security/            # Message-provenance security module
    ├── SentinelCore.Orchestrations/      # Agents, workflows, safety, MCP, and DI
    └── SentinelCore.UI/                  # Active WPF composition root
```

The solution (`SentinelCore.slnx` at the repository root) contains these five projects. `SentinelCore.Tests` and a `SentinelCoreService` scaffold are not currently solution members.

### Projects and Their Responsibilities

| Project | Role | Project dependencies |
| --------- | ------ | -------------- |
| `SentinelCore.Contracts` | Shared contracts, settings, events, MCP definitions, and abstractions | None |
| `SentinelCore.CaseFlowEngine` | EF Core-backed case lifecycle and persistence | `SentinelCore.Contracts` |
| `SentinelCore.Security` | Message provenance: HMAC-SHA256 signing, fixed source registry, fail-closed validation, quarantine | None (standalone library; package dependencies only) |
| `SentinelCore.Orchestrations` | Agent factory, workflows, executors, safety rules, MCP, RAG, and DI registration | `SentinelCore.Contracts`, `SentinelCore.CaseFlowEngine`, `SentinelCore.Security` |
| `SentinelCore.UI` | Active WPF host and composition root | `SentinelCore.Contracts`, `SentinelCore.Orchestrations`, `SentinelCore.CaseFlowEngine` |

### Dependency Graph

```text
┌──────────────────────┐
│  SentinelCore.UI      │  ← WPF host (composition root)
└──────┬───────┬───────┘
       │       │
       ▼       ▼
┌──────────────┐  ┌──────────────────────┐
│  Contracts   │◀─┤  Orchestrations       │
└──────┬───────┘  └──────┬───────────────┘
       │                  │
       ▼                  ▼
┌──────────────────┐  ┌──────────────────┐
│  CaseFlowEngine  │◀─┤  Orchestrations  │
└──────────────────┘  │  (also depends   │
                       │  on Contracts)   │
                       └──────────────────┘
```

> **Note:** `SentinelCore.Orchestrations` references both `SentinelCore.Contracts` and `SentinelCore.CaseFlowEngine`. This allows the workflow layer to access case lifecycle operations directly (e.g., `NewCaseExecutor` calls `ICaseFlowEngine.CreateCaseAsync`).

### Layer Architecture

```text
┌─────────────────────────────────────────────────────────────┐
│  SentinelCore.UI                                            │
│  WPF application — composition root, bootstraps DI, chat UI │
├─────────────────────────────────────────────────────────────┤
│  SentinelCore.Orchestrations / Infrastructure / DI          │
│  Wiring layer — registers all services                       │
├─────────────────────────────────────────────────────────────┤
│  Workflows                                                   │
│  (TheCoreWorkflow, CustomGroupWorkflow;                      │
│   selected via IOrchestrationFactory)                        │
├─────────────────────────────────────────────────────────────┤
│  Agents & Safety                                             │
│  (SentinelAgentFactory, AgentPresetDefinition,              │
│   ModelResolver, AgentToolSelection, SafetyRuleEngine)       │
├─────────────────────────────────────────────────────────────┤
│  Executors                                                   │
│  (SafetyExecutor, SafetyReviewExecutor, PatternCheck,         │
│   WhiteList, TheCoreSwitch, SignalClassifier, NewCase,        │
│   DirectAnswer, TerminateWorkflow, SubWorkflow)               │
├─────────────────────────────────────────────────────────────┤
│  CaseFlow                                                    │
│  (ICaseFlowEngine, CaseFlowEngine)                           │
├─────────────────────────────────────────────────────────────┤
│  Contracts / Abstractions                                    │
│  (ISystemReporter, ICaseFlowEngine, IEvidenceStore,          │
│   ISignalRepository, IPatternMemoryStore, IMcpServerRegistry, │
│   ISentinelCoreEvents, SentinelCoreSettings,                 │
│   CaseStatus, Signal, Case, Evidence, etc.)                  │
└─────────────────────────────────────────────────────────────┘
```

### Dependency Rules

| Rule | Description |
| ------ | ------------- |
| **Contracts is zero-dependency** | `SentinelCore.Contracts` contains only pure DTOs, settings, abstractions, and events. No project references — only NuGet packages. |
| **Security is standalone** | `SentinelCore.Security` has no project references (package dependencies only). Its csproj forbids depending on any SentinelCore project; other projects may reference it. |
| **CaseFlowEngine depends on Contracts only** | `SentinelCore.CaseFlowEngine` references `SentinelCore.Contracts` for abstractions and DTOs. |
| **Orchestrations depends on Contracts + CaseFlowEngine + Security** | `SentinelCore.Orchestrations` references all three projects. It needs `ICaseFlowEngine` for case operations in workflow executors and the provenance service for the workflow gates. |
| **UI depends on Contracts + Orchestrations + CaseFlowEngine** | `SentinelCore.UI` references the orchestrations, contracts, and case-flow projects; it reaches Security types transitively through Orchestrations. |
| **Orchestration abstractions live in Orchestrations** | Current orchestration, agent-factory, and tool-selection interfaces are defined in `SentinelCore.Orchestrations.Abstractions`. |
| **Safety types live in Orchestrations** | `ISafetyRule`, `SafetyRuleEngine`, `SafetyEvaluationContext`, `SafetyRuleResult`, `SafetyAction`, `SafetySeverity` are in `SentinelCore.Orchestrations.SafetyEngine`. |

### Forbidden Dependency Directions

- Contracts → Orchestrations ❌ (Contracts must be pure)
- Contracts → CaseFlowEngine ❌ (Contracts must be pure)
- Contracts → Security ❌ (Contracts must be pure)
- CaseFlowEngine → Orchestrations ❌ (CaseFlow must not depend on orchestration)
- Security → Orchestrations ❌ (the security module is a standalone library)
- Security → CaseFlowEngine ❌ (the security module is a standalone library)
- Security → UI/Hosts ❌

### Namespace Convention

All namespaces use the `SentinelCore.*` root. Namespaces **must** match the folder path relative to the project root.

Key namespace mappings:

| Project | Namespaces |
| --------- | ----------- |
| Contracts | `SentinelCore.Contracts.Abstractions`, `SentinelCore.Contracts.CaseFlow`, `SentinelCore.Contracts.Cfe`, `SentinelCore.Contracts.Contracts`, `SentinelCore.Contracts.Events`, `SentinelCore.Contracts.Mcp` |
| CaseFlowEngine | `SentinelCore.CaseFlowEngine.CaseFlow`, `SentinelCore.CaseFlowEngine.DBEntities`, `SentinelCore.CaseFlowEngine.Persistence`, `SentinelCore.CaseFlowEngine.Infrastructure.DependencyInjection` |
| Security | `SentinelCore.Security`, `SentinelCore.Security.Cryptography`, `SentinelCore.Security.Sources`, `SentinelCore.Security.Quarantine`, `SentinelCore.Security.Infrastructure.DependencyInjection` |
| Orchestrations | `SentinelCore.Orchestrations.Abstractions`, `SentinelCore.Orchestrations.Agents` (incl. `.AgentPresets`, `.Core.Tools`, `.Middleware`), `SentinelCore.Orchestrations.Application`, `SentinelCore.Orchestrations.Exceptions`, `SentinelCore.Orchestrations.Infrastructure` (incl. `.DependencyInjection`, `.Diagnostics`), `SentinelCore.Orchestrations.Mcp`, `SentinelCore.Orchestrations.Models`, `SentinelCore.Orchestrations.Personas`, `SentinelCore.Orchestrations.Providers`, `SentinelCore.Orchestrations.Rag`, `SentinelCore.Orchestrations.SafetyEngine` (incl. `.Rules`), `SentinelCore.Orchestrations.Services`, `SentinelCore.Orchestrations.Workflows` (incl. `.Executors`, `.Helpers`) |
| Host (UI) | `SentinelCore.UI`, `SentinelCore.UI.Converters`, `SentinelCore.UI.Models`, `SentinelCore.UI.Services` |

### Key Architectural Patterns

1. **Workflow-based orchestration** - `TheCoreWorkflow` composes a provenance gate, safety gate, pattern check, security re-check, whitelist gate, deterministic chat-type routing, and a Magentic investigation sub-workflow.
2. **Preset-based agent construction** - `SentinelAgentFactory` resolves an `AgentPreset`, model tier, instructions, and explicit tool selection before constructing the MAF agent.
3. **Optional persistence opt-in** - `AddSentinelCore` registers default case-flow services; a host opts into the EF Core-backed module with `AddCaseFlowEngine`, whose connection-string overload also registers the `DbContext` factory.
4. **Factory-managed persistence lifetimes** - persistence consumers use `IDbContextFactory<TContext>` and create one short-lived context per operation.
5. **Rule-based safety gate** - the active workflow evaluates input through `SafetyExecutor` and `SafetyRuleEngine`, stamping the verdict metadata the routing predicates read. The middleware-oriented `SafetyEngineAgent` remains a separate surface and is not the active workflow gate.
6. **Live MCP tool selection** - MCP and local tools are merged at agent creation and filtered through `AgentToolSelection` domain or name rules.
7. **Host-owned logging and telemetry** - library services publish through `ISystemReporter` and the host owns logging and OpenTelemetry configuration.
8. **Fail-closed message provenance** - every message entering The Core workflow is source-stamped and HMAC-signed at the UI entry point, validated at the workflow entry gate (nonce-consuming), and re-checked at the model boundary; rejected messages are quarantined and never reach a model. See [SecurityComponent.md](./SecurityComponent.md).

### Key Components

- **Contracts** - Shared interfaces, models, configuration, events, and MCP contracts; no solution project dependencies.
- **CaseFlowEngine** - Case lifecycle and EF Core persistence, registered by a composition root when required.
- **Security** - Standalone message-provenance module: HMAC-SHA256 signature stamping over a fixed source registry, fail-closed validation, and an ACL-protected file-backed quarantine store.
- **Orchestrations** - Agent construction, model resolution, workflow and executor composition, safety rules, MCP integration, RAG services, and DI extensions.
- **Agents** - Presets created through `ISentinelAgentFactory`: Core, Manager, Worker, Evidence Collector, Adversarial Analyst, Safety, Utility, Classifier, Aggregator/Report Writer.
- **Safety** - Thirteen default `ISafetyRule` implementations in the workflow safety executor, plus the separate safety-agent rule engine surface.
- **Workflows** - `TheCoreWorkflow` is the configured production orchestration; `CustomGroupWorkflow` is the secondary group-workflow implementation selectable via `OrchestrationType`.
- **Events** - `ISystemReporter` distributes diagnostics to logging and the host event stream; `ISentinelCoreEvents` carries application-facing activity over unified output channels.
- **Host** - `SentinelCore.UI` owns host startup, model configuration, EF registration, MCP initialization, navigation, and shutdown.

### Projects in Detail

#### SentinelCore.Contracts

- Defines the shared configuration, event, MCP, persistence, reporting, and case abstractions consumed by the other projects.
- Has no project references. Package dependencies do not change its architectural role as the foundation layer.

#### SentinelCore.Orchestrations

- Contains `SentinelAgentFactory`, `SentinelChatClientFactory`, model-tier resolution, `TheCoreWorkflow`, workflow executors, MCP lifecycle management, RAG services, safety rules, and service registration.
- References `SentinelCore.Contracts`, `SentinelCore.CaseFlowEngine`, and `SentinelCore.Security`.

#### SentinelCore.CaseFlowEngine

- Contains the EF Core implementation of `ICaseFlowEngine` and the case-related persistence stores.
- References only `SentinelCore.Contracts`.
- The module is optional at library level and is enabled explicitly by the composition root.

#### SentinelCore.Security

- Standalone message-provenance security module: HMAC-SHA256 signing of `ChatMessage` via `AdditionalProperties` stamps, fail-closed validation, fixed build-time source registry, and an ACL-protected file-backed quarantine store. See [SecurityComponent.md](./SecurityComponent.md) and [ADR-008](./ADR/008-Message-Provenance-Security-Module.md).
- No project references. Consumed by `SentinelCore.Orchestrations` (workflow entry gate and model-boundary re-check) and reached by `SentinelCore.UI` (entry-point stamping) through Orchestrations.

#### SentinelCore.UI

- Active WPF host and composition root.
- References `SentinelCore.Contracts`, `SentinelCore.Orchestrations`, and `SentinelCore.CaseFlowEngine`; owns host configuration, model persistence, MCP startup, UI navigation, and shutdown.

### Related Documents

- [ContractsComponent.md](./ContractsComponent.md) - Contracts layer details
- [OrchestrationComponent.md](./OrchestrationComponent.md) - Orchestration layer details
- [CaseFlowEngineComponent.md](./CaseFlowEngineComponent.md) - Case flow engine details
- [SafetyRailsComponent.md](./SafetyRailsComponent.md) - Safety engine details
- [DynamicAgentsComponent.md](./DynamicAgentsComponent.md) - Agent construction details
- [ToolingComponent.md](./ToolingComponent.md) - Current tool-group and selection design
- [MemoryLayerComponent.md](./MemoryLayerComponent.md) - Pattern-memory implementation status
- [PersistenceComponent.md](./PersistenceComponent.md) - Persistence and DbContext factory rules
- [ProjectTerminology.md](./ProjectTerminology.md) - Canonical terminology

## Current Host and Registration Flow

The WPF host is the active composition root. It calls `AddSentinelCore` and opts into persistence with the connection-string overload of `AddCaseFlowEngine`, which registers the `DbContext` factory in the same call so the host never references EF context types. Security registration is wired inside `AddSentinelCore` via `AddSentinelSecurity`. The host registers its UI services through `AddSentinelCoreUi`.

```text
SentinelCore.UI
    |
    +-- AddSentinelCore
    |       +-- orchestration and agent factory
    |       +-- workflow and executor registrations
    |       +-- MCP registry and in-process tools
    |       +-- message provenance security (AddSentinelSecurity)
    |       +-- default case-flow services
    |
    +-- AddCaseFlowEngine(connectionString)
    |       +-- EF Core-backed case lifecycle services
    |       +-- AddDbContextFactory<SentinelCoreDBContext>
    |
    +-- AddSentinelCoreUi
            +-- UI services, ViewModels, and navigation
```

## Authoritative References

- [Pattern Lock](../architecture/pattern-lock.md) - Authoritative architectural constraints
- [Documentation Manifest](./Documentation-Manifest.md) - Document inventory, status, and classification
- [Project Terminology](./ProjectTerminology.md) - Canonical domain and system terms
- [Orchestration Component](./OrchestrationComponent.md) - Current workflow and execution surfaces
- [Tooling Component](./ToolingComponent.md) - Tool domains and agent tool selection
- [Persistence Component](./PersistenceComponent.md) - EF Core storage and lifetime rules
- [Safety Engine Component](./SafetyEngineComponent.md) - Current safety rules and execution status

Use this document when evaluating the current solution boundaries, selecting an integration point, or reviewing a proposed architectural change.

## Change Table

| Version | Date | Author | Change summary |
| --- | --- | --- | --- |
| 2.0.0 | unknown | unknown | Removed duplicated and contradictory architecture descriptions; aligned project membership, dependencies, host registration, and authoritative links with the current codebase. |
| 2.1.0 | 2026-11-20 | Copilot | Added the SentinelCoreSecurity message-provenance module: folder tree, project table, dependency rules, forbidden directions, namespaces, project details, and the fail-closed provenance pattern. |
| 2.2.0 | unknown | Kyle Crowder | Aligned with the restructured solution: five-project membership with Security moved into `projects/`, corrected csproj reference tables and forbidden directions, added the `SentinelCore.Contracts.*` namespace root, current Orchestrations namespace list, the `SecurityGate` model-boundary pattern, and the single-call `AddCaseFlowEngine(connectionString)` registration flow; removed Tests/Service project sections. |
