# Case Flow Engine Component

**Class:** Reference
**Status:** Current behavior

This document describes how the Case Flow Engine is implemented today. It is not authority for intent (see [Case Flow Engine Design](CaseFlowEngineComponent-Design.md)) or for invariants (see [Case Flow Engine Protocol](CaseFlowEngine-Protocol.md)).

## Projects and namespaces

All of the engine's code is in `projects/SentinelCore.CaseFlowEngine`. The project depends only on `SentinelCore.Contracts`.

| Folder | Namespace | Contents |
| --- | --- | --- |
| `Lifecycle/` | `SentinelCore.CaseFlowEngine.Lifecycle` | `ICaseFlowEngine`, `CaseFlowEngine` (implementation and transition map), `CaseFlowException` |
| `Contracts/` | `SentinelCore.CaseFlowEngine.Contracts` | `ICaseFile` interface |
| `Infrastructure/` | `SentinelCore.CaseFlowEngine.Infrastructure` | `CaseFile` (implementation), `DependencyInjection/CaseFlowEngineBuilderExtensions` |
| `DBEntities/` | `SentinelCore.CaseFlowEngine.DBEntities` | `SentinelCoreDBContext`, its factory, reverse-engineered `Data/Entities` and `Data/Config` files, and the T4 template that emits them |
| `Persistence/` | `SentinelCore.CaseFlowEngine.Persistence` | `WhitelistStore`, mapping extensions, and case-row helpers |

Domain vocabulary lives in `SentinelCore.Contracts.CaseFlow`: `Case`, `Signal`, `Evidence`, `PatternMemory`, `Remediation`, `CaseStatus`, `WhitelistMatch`, and `WhitelistEntryItem`.

## Registration

`CaseFlowEngineBuilderExtensions.AddCaseFlowEngine(IServiceCollection, string)`:

1. validates the service collection and rejects an empty or whitespace connection string;
2. registers `IDbContextFactory<SentinelCoreDBContext>` with the SQL Server provider;
3. registers `ICaseFile → CaseFile` (scoped);
4. registers `ICaseFlowEngine → CaseFlowEngine` (transient).

`AddSentinelCore` reads the `SENTINEL_CORE` connection string from the environment and calls this registration with it, so the CFE is required, not optional. A missing variable throws in `AddSentinelCore`; an empty value is rejected by the engine registration. `AddSentinelCore` also registers `IWhitelistStore → WhitelistStore`, whose implementation lives beside the engine.

## Database model

`SentinelCoreDBContext` (SQL Server) exposes these sets:

| DbSet | Table |
| --- | --- |
| `Artifacts` | Artifacts |
| `Cases` | Cases |
| `CaseReports` | CaseReports |
| `Contradictions` | Contradictions |
| `Evidences` | Evidences |
| `PatternMemories` | PatternMemories |
| `Remediations` | Remediations |
| `Signals` | Signals |
| `SignalWhitelists` | SignalWhitelists |
| `SupportingCorrelations` | SupportingCorrelations |

Notable schema facts:

- `Case.Id` is an integer identity key; case ids throughout the facade are `int`.
- `SignalEntity.Embedding` is a SQL `vector(1024)` column; the pattern-memory entity carries four `vector(1024)` columns (signal, summary, conclusion, finding) and draws its identity from the dedicated SQL sequence `dbo.PatternMem_seq` (start 234, increment 1, cycle, min 1, max 999999).
- Whitelist storage is the `SignalWhitelists` table only: integer id, integer `SignalId` foreign key into `Signals`, entry/editor audit columns (`Created`/`CreatedBy`, `Updated`/`UpdatedBy`), `HitCount`, `LastHit`, `IsActive`, and `Notes`. There is no separate whitelist-hit table; hit statistics are recorded on the entry itself.
- No provisioning script ships in the repository: the engine validates and persists but does not create its schema. Deploying the tables and the sequence is an external prerequisite.

## Lifecycle implementation

`ICaseFlowEngine` is the public facade:

| Member | Behaviour |
| --- | --- |
| `CreateCaseAsync(Signal, CancellationToken)` | Creates the case record for a signal |
| `AdvanceCaseAsync(int, CaseStatus, CancellationToken)` | Validates and applies a status transition |
| `GetAllowedTransitions(int)` | Returns the permitted targets for a status; an unmapped status yields an empty list |
| `GetCaseByIdAsync(int, CancellationToken)` | Reads one case |
| `GetCaseCountByStatusAsync(CaseStatus, CancellationToken)` | Counts cases in one status |
| `GetCaseStatusCountsAsync(CancellationToken)` | Counts cases per status |

The permitted transition edges are exactly the map in the [protocol document](CaseFlowEngine-Protocol.md); the engine refuses an invalid transition with `CaseFlowException` at the public boundary rather than repairing it. `CaseStatus` values are `Initialized`, `Open`, `Analysis`, `Investigation`, `Review`, `AwaitingInput`, `Escalated`, `Alerted`, `Blocked`, `Complete`, `Cancelled`, `Closed`.

Every operation uses a short-lived `SentinelCoreDBContext` from the injected `IDbContextFactory`; the engine never holds a context across calls.

## Case File

`ICaseFile` (implemented by `CaseFile`) owns the contents of a case — the report writes in the current surface. It owns the write, its stamp, and the refusal of a case that does not exist; `PersistReportExecutor` in the orchestration layer resolves the run's case id from shared workflow state and delegates the report write to it. The case record is additive by design: entries are recorded, never mutated.

## Callers

| Caller | Facade use |
| --- | --- |
| `NewCaseExecutor` (orchestrations) | `CreateCaseAsync` |
| `CaseEngineTools` (The Core's local tools) | `CreateCaseAsync` |
| `CaseStatusRouterExecutor` (orchestrations) | `AdvanceCaseAsync` |
| `CaseDetailViewModel` (UI) | `GetAllowedTransitions` |
| `PersistReportExecutor` (orchestrations) | `ICaseFile.RecordReportAsync` |

## Current limits

These are facts about the current code, reported so they are not mistaken for completed features:

- The whitelist store's `FindMatchAsync` (matching) and `GetEntriesAsync` (listing) are unimplemented seams; only deactivation is implemented.
- A durable audit-trail/history mechanism is not implemented; the case record is additive by intent, and the file logger records activity, but the engine has no dedicated history store.
- Persistence capability is separate from adoption: a store may exist and be correct while the workflow does not yet call it.
- No dedicated lifecycle tests are present in the test projects at present; the engine's invariants are pinned by the protocol document rather than by an executed suite.

## Change table

| Version | Date | Author | Change summary |
| ------- | ---- | ------ | -------------- |
| 1.0.0 | unknown | KyleC69 | Initial version: namespaces, database model, lifecycle facade, registration, case file, callers, and current limits, verified against the codebase |
