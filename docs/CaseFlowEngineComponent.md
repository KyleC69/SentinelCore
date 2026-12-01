# Case Flow Engine Design

## Responsibility

The Case Flow Engine (CFE) is the deterministic owner of case lifecycle state. It never reasons, selects a tool, or calls a model. Every workflow status mutation must cross its `ICaseFlowEngine` boundary.

The CFE project also owns the EF Core implementation of:

- `IEvidenceStore`
- `IPatternMemoryStore`
- `ISignalRepository`
- `IWhitelistStore`

## Namespaces

Every CFE type lives in a namespace whose name differs from every type it contains, so a type name
never shadows the segment it sits in:

| Namespace | Contents |
| --- | --- |
| `SentinelCore.CaseFlowEngine.Lifecycle` | `ICaseFlowEngine`, `CaseFlowEngine`, `CaseFlowException` |
| `SentinelCore.CaseFlowEngine.Persistence` | The EF-backed stores, mapping extensions, and design-time factory |
| `SentinelCore.CaseFlowEngine.DBEntities` | The generated entities and `SentinelCoreDBContext` |
| `SentinelCore.CaseFlowEngine.Infrastructure` | `Throw` |
| `SentinelCore.CaseFlowEngine.Infrastructure.DependencyInjection` | `AddCaseFlowEngine` |

The lifecycle namespace was previously `SentinelCore.CaseFlowEngine.CaseFlow`, which made the type
`CaseFlowEngine` share a name with its own namespace segment — `namespace SentinelCore.CaseFlowEngine.CaseFlow`
contained `class CaseFlowEngine`, and a `using SentinelCore.CaseFlowEngine.CaseFlow;` in a file that also
referenced `CaseFlowEngine` resolved ambiguously. Type and namespace names are now disjoint.

## Two databases

The solution targets **two separate databases**, one per project:

| Connection setting | Purpose | Project | Status |
| --- | --- | --- | --- |
| `SENTINEL_CORE` | Case Flow Engine and internal case data | `SentinelCore.CaseFlowEngine` | Wired end to end |
| `REMOTEKB` | Remote knowledge source, locally indexed; entity types stay external to minimise local overhead | `SentinelCore.RemoteKb` | Scaffolded, not yet wired to callers |

The databases are deliberately kept in **separate projects**. Knowledge retrieval references
`SentinelCore.RemoteKb` only; it never takes a transitive dependency on the case lifecycle engine, and
Power Tools regeneration for the RemoteKB database is scoped to its own project and its own
`efpt.config.json`.

`SentinelCore.RemoteKb` mirrors the CFE pattern on purpose: its own context
(`SentinelRAGDBContext`), its own design-time factory, and its own registration seam
(`AddRemoteKb(connectionString)`), which registers `IDbContextFactory<SentinelRAGDBContext>` together
with the stores it feeds — the same "register the factory with its stores" rule `AddCaseFlowEngine`
follows.

Because the contexts are per-project, `DbContextExtensions` and `OutputParameter<TValue>` exist twice,
once in each project. That duplication is intentional: each is generated for its own database. Do not
consolidate them.

`REMOTEKB` is a **required** startup setting, so its persistence scaffolding is planned-work seed, not
dead code. Unwired code in an actively built system is intent: absence of callers is never evidence
that something is unused.

## Aggregate

The current contract aggregate is:

```text
Case
├── Signal
├── EvidenceItems[]
├── RemediationItems[]
├── CaseTranscript
├── Status
└── timestamps
```

Each case starts in `Open`. The investigation output also has an `InvestigationObjective` design model, but the contract `Case` currently does not expose a dedicated objective/outcome property.

## Lifecycle

The following transitions are hard-coded in `CaseFlowEngine`:

| From | Allowed targets |
| --- | --- |
| Open | Analysis, Cancelled |
| Analysis | Investigation, AwaitingInput, Blocked, Cancelled |
| Investigation | Review, AwaitingInput, Blocked, Escalated, Alerted, Cancelled |
| Review | Complete, Investigation, AwaitingInput, Escalated, Cancelled |
| AwaitingInput | Investigation, Escalated, Cancelled |
| Escalated | Investigation, AwaitingInput, Blocked, Alerted, Cancelled |
| Alerted | Escalated, Blocked, Cancelled |
| Blocked | AwaitingInput, Escalated, Alerted, Cancelled |
| Complete | Closed |
| Cancelled | Closed |
| Closed | None |

`AdvanceCaseAsync` loads the case, validates the proposed edge, updates status/timestamp, and saves. Invalid transitions fail with a domain-specific wrapped error at the public boundary.

```mermaid
stateDiagram-v2
    [*] --> Open
    Open --> Analysis
    Analysis --> Investigation
    Investigation --> Review
    Review --> Complete
    Complete --> Closed

    Open --> Cancelled
    Analysis --> AwaitingInput
    Analysis --> Blocked
    Investigation --> AwaitingInput
    Investigation --> Escalated
    Investigation --> Alerted
    Investigation --> Blocked
    Review --> Investigation
    Review --> Escalated
    Review --> AwaitingInput
    AwaitingInput --> Investigation
    AwaitingInput --> Escalated
    Escalated --> Investigation
    Escalated --> AwaitingInput
    Escalated --> Blocked
    Escalated --> Alerted
    Alerted --> Escalated
    Alerted --> Blocked
    Blocked --> AwaitingInput
    Blocked --> Escalated
    Blocked --> Alerted
    Cancelled --> Closed
    Closed --> [*]
```

## Case creation

`CreateCaseAsync(Signal)` maps the contract signal to an EF entity, starts a transaction, adds the case and signal graph, saves, commits, and returns the numeric database id. Synchronous creation is also exposed for compatibility and uses a transaction.

`NewCaseExecutor` supplies the operator prompt as a `Signal` with source `UIPrompt`. The UI **Create Case** page supplies the operator's explicit description and source.

## Persistence model

`SentinelCoreDBContext` includes:

- cases
- signals
- artifacts
- evidence
- remediations
- investigation objectives
- pattern memory
- whitelist entries/hits

Signal and pattern-memory sequences are declared in EF model configuration. A partial model file owns whitelist mappings so generated CFE files do not erase them.

Every store uses `IDbContextFactory<SentinelCoreDBContext>` and creates a short-lived context. The context is never stored across asynchronous operations.

## Registration

`AddCaseFlowEngine(connectionString)`:

1. registers `IDbContextFactory<SentinelCoreDBContext>` with SQL Server;
2. removes any existing registration for the CFE interfaces;
3. registers transient EF-backed implementations.

The CFE is **required**, not optional. `AddSentinelCore(...)` calls this method with
`SentinelCoreSettings.SqlConnectionString`, so a host that registers the platform in one call gets
a complete, resolvable service graph. There is no disconnected mode and no null-object
fallback: a host that cannot reach the database cannot run the platform.

The seam lives in this project rather than in `AddSentinelCore` because the CFE owns its own EF
model, context factory, and stores; keeping it here means the dependency direction stays
CFE → Contracts and EF types never appear in the orchestration layer's registration.

The method is idempotent: each registration is preceded by `RemoveAll`, so a repeated call
replaces rather than duplicates.

## Evidence and reports

`IEvidenceStore` supports appending and retrieving evidence by case id, and its implementation exists. The active orchestration does not yet call it: `PersistEvidence` is explicitly a pass-through stub. Remediation and report persistence follow the same incomplete integration boundary.

This is an important separation:

- persistence capabilities are implemented in the CFE;
- workflow adoption is incomplete in Orchestrations.

## Whitelist storage

Whitelist persistence is part of the CFE:

- exact text matching uses `SignalTextFingerprint`;
- failed embedding generation does not prevent an exact-text match;
- semantic matching compares only vectors from the same embedding model;
- adding an existing fingerprint is idempotent and can refresh notes;
- every suppression can be recorded as `SignalWhitelistHit`;
- adding/removing an entry updates matching persisted signal flags.

## UI interaction

The Case pages depend only on `ICaseFlowEngine`:

- **Create Case** constructs a `Signal`;
- **Case List** reads grouped status counts;
- **Case Detail** loads one case and exposes only transitions returned by `GetAllowedTransitions`.

The Case List drill-down data population is currently incomplete; summary counts are implemented.

## Current limits

- The checked-in `migration.sql` does not provision the complete schema.
- Only `CaseFlowEngine` status transition methods enforce workflow progression; the active graph currently creates cases but has no implemented transitions through all statuses.
- No durable workflow checkpoint/resume model is present.
- Pattern-memory and evidence stores exist but are not fully wired into the active investigation graph.

