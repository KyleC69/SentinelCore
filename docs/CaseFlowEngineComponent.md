# Case Flow Engine Design

## Responsibility

The Case Flow Engine (CFE) is the deterministic owner of case lifecycle state. It never reasons, selects a tool, or calls a model. Every workflow status mutation must cross its `ICaseFlowEngine` boundary.

The CFE project also owns the EF Core implementation of:

- `IEvidenceStore`
- `IPatternMemoryStore`
- `ISignalRepository`
- `IWhitelistStore`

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
2. replaces/removes any existing service for the CFE interfaces;
3. registers transient EF-backed implementations.

This overload keeps EF types out of a typical host's source code. The current WPF host opts into the CFE explicitly.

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

