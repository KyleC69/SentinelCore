---
title: "Case Flow Engine Component"
status: Active
component: CaseFlowEngine
last_updated: 2026-11-29
version: v2.1
---

# Case Flow Engine Component

This document describes the optional case-flow module while retaining older model and safety examples as historical reference.

## Current Implementation

- `AddSentinelCore` registers default `ICaseFlowEngine` services. A host enables the EF-backed implementation through `AddCaseFlowEngine`; the connection-string overload also registers the required `IDbContextFactory<SentinelCoreDBContext>`.
- The active persistence services consume `IDbContextFactory<SentinelCoreDBContext>` and create one context per operation under pattern lock PL-7.
- `CaseFlowEngine` owns transition validation against its `AllowedTransitions` dictionary and persistence-facing case operations.
- Case advancement is not gated by removed `ISafetyMiddleware` types; current safety evaluation is a workflow concern.
- Case identifiers are `int` database identity keys; `CaseStatus` has 11 statuses and defines no `Initialized` member.

Use this document when changing case lifecycle behavior, persistence registration, or host opt-in semantics.

## Historical and Design Reference

## 1. Purpose & Role

The **Case Flow Engine (CFE)** is the **single owner of case lifecycle state**. It owns the deterministic state machine that drives a case from `Open` through investigation to `Complete`, `Cancelled`, or `Closed`. It does not orchestrate agents, reason over evidence, or execute tools — it only advances state, persists records, and enforces invariants.

**Key principle:** The CFE is the *source of truth* for `CaseStatus`. No agent, orchestrator, or host may mutate case status directly.

**Role in the system:**

- **Single source of truth** for case state and progression.
- **Owner of the case lifecycle**: defines and enforces allowed states and transitions.
- **Guardrail for scope**: prevents uncontrolled branching, looping, or state drift.

The CFE is *not* an agent and does *not* call LLMs directly. It is a deterministic state machine that manages the case state.

---

## 2. Responsibilities

- **Case creation** from a `Signal` (the triggering event)
- **State transitions** via `AdvanceCaseAsync(caseId, newStatus)` with validation
- **Persistence coordination** through `IDbContextFactory<SentinelCoreDBContext>` and the persistence stores (`IEvidenceStore`, `ISignalRepository`, `IPatternMemoryStore`)
- **Evidence linkage** — every evidence item is tied to its case
- **Signal-to-case binding** — atomic creation of `Signal` + `Case` + FK link in one transaction

---

## 3. Core Abstractions

### `ICaseFlowEngine` (`SentinelCore.CaseFlowEngine.CaseFlow.ICaseFlowEngine`)

```csharp
public interface ICaseFlowEngine
{
    Task AdvanceCaseAsync(int caseId, CaseStatus status, CancellationToken cancellationToken = default);
    int CreateCase(Signal signal, CancellationToken cancellationToken = default);
    Task<int> CreateCaseAsync(Signal signal, CancellationToken cancellationToken = default);
    IReadOnlyList<CaseStatus> GetAllowedTransitions(int status);
    Task<Case?> GetCaseByIdAsync(int caseId, CancellationToken cancellationToken = default);
    Task<int> GetCaseCountByStatusAsync(CaseStatus status, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<CaseStatus, int>> GetCaseStatusCountsAsync(CancellationToken cancellationToken = default);
}
```

- `CreateCase(Signal)` / `CreateCaseAsync(Signal)` → returns the `int` case identifier. Creates `Case` with `Status = CaseStatus.Open` and persists the `Signal` + `Case` + FK link atomically in one transaction.
- `AdvanceCaseAsync(int, CaseStatus)` → validates the transition against `AllowedTransitions`, then updates `CaseStatus` and `UpdatedAt` on the case entity.
- `GetCaseCountByStatusAsync(CaseStatus)` → count for a single status.
- `GetCaseStatusCountsAsync()` → counts for **all** statuses in one grouped query; statuses with no cases report zero. UI list/count screens must use this instead of per-status loops (see PL-8.6).
- `GetCaseByIdAsync(int)` → the case with the given database identifier, or `null` when not found.
- `GetAllowedTransitions(int)` → the statuses reachable from the given status per the lifecycle map; UIs use this to offer only legal advance targets.

### `CaseStatus` (`SentinelCore.Contracts.Cfe.CaseStatus`)

**11-state deterministic lifecycle enum** (with XML docs on each value; the file is marked as the source of truth — there are no valid statuses beyond it):

| Value | Ordinal | Meaning |
| ------- | --------- | --------- |
| `Open` | 0 | Case created, awaiting analysis |
| `Analysis` | 1 | Investigation objective formed, ready for the investigation stage |
| `Investigation` | 2 | Magentic group orchestration team investigating |
| `Review` | 3 | Report writer reviewing findings and generating the final report |
| `AwaitingInput` | 4 | Blocked on external input (user, external system) |
| `Escalated` | 5 | Escalated to human/on-call |
| `Alerted` | 6 | Alert fired (pager, ticket, webhook) |
| `Blocked` | 7 | Terminal safety rule tripped; human intervention required |
| `Complete` | 8 | Confidence threshold achieved; human must confirm before closing |
| `Cancelled` | 9 | Cancelled by user; reopenable with justification |
| `Closed` | 10 | Terminal archived state |

### `Case` (`SentinelCore.Contracts.CaseFlow.Case`)

Aggregate root for a case:

```csharp
public sealed class Case
{
    public Case()
    {
        Status = CaseStatus.Open;
    }

    public string CaseTranscript { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public ICollection<Evidence> EvidenceItems { get; set; } = new List<Evidence>();
    public int Id { get; set; } // DB INTERNAL tracking
    public InvestigationObjective? InvestigationObjective { get; set; }
    public InvestigationOutcome? InvestigationOutcome { get; set; }
    public DateTime OpenedAt { get; set; } = DateTime.Now;
    public ICollection<Remediation> RemediationItems { get; set; } = new List<Remediation>();
    public Signal Signal { get; set; } = null!;
    public CaseStatus Status { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
```

The constructor defaults `Status` to `Open`, and a case always carries exactly one initiating `Signal`. `InvestigationOutcome` records root cause, resolution, impact, remediation list, and confidence. The `InvestigationObjective` contract class exists but currently fails to compile against `CaseStatus.Initialized`, a member that no longer exists — see the open items below.

The persistence mapping in `SentinelCore.CaseFlowEngine.Persistence.CaseEntityExtensions` maps this aggregate to and from `CaseEntity`.

### `Signal` (`SentinelCore.Contracts.CaseFlow.Signal`)

Triggering event that spawns a case:

```csharp
public sealed class Signal
{
    public Signal() { /* defaults for string members */ }
    public Signal(string signalText, string source)
    {
        SignalText = signalText;
        Source = source;
        Timestamp = DateTime.UtcNow;
    }

    public int Id { get; set; }
    public string Notes { get; set; }
    public string OrigPrompt { get; set; }
    public int SignalId { get; set; }
    public string SignalText { get; set; }
    public string Source { get; set; }
    public DateTime Timestamp { get; set; }
}
```

### `Evidence` (`SentinelCore.Contracts.CaseFlow.Evidence`)

Evidence item attached to a case:

```csharp
public sealed class Evidence
{
    public Case Case { get; set; } = null!;
    public int CaseId { get; set; }
    public string CaseTranscript { get; set; } = null!;
    public string CollectorAgent { get; set; } = null!;
    public double Confidence { get; set; }
    public string ContentJson { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public int Id { get; set; }
    public string Observation { get; set; } = null!;
    public DateTime ObservedAt { get; set; }
    public string SourcePath { get; set; } = null!;
    public string SourceType { get; set; } = null!;
    public DateTime Timestamp { get; set; }
    public string Type { get; set; } = null!;
}
```

Evidence records what was observed, where it came from, who collected it, and a `Confidence` value between 0 and 1.

### `PatternMemoryResult` (`SentinelCore.Contracts.Abstractions.PatternMemoryResult`)

Read-only query result for pattern memory entries; see [MemoryLayerComponent.md](./MemoryLayerComponent.md).

> The remaining `InvestigationPlan`, `InvestigationPlanStep`, `Resolution`, and `PatternMemory` examples below are historical design records. The current contracts contain `InvestigationObjective` and `InvestigationOutcome` instead of a plan/step/resolution shape, and pattern memory results are `PatternMemoryResult` DTOs.

---

## 4. Persistence Layer (EF Core — `SentinelCore.CaseFlowEngine`)

### `SentinelCoreDBContext`

EF Core `DbContext` (generated by EF Core Power Tools in `DBEntities/`) with 7 `DbSet`s:

```csharp
public virtual DbSet<ArtifactEntity> ArtifactEntities { get; set; }
public virtual DbSet<CaseEntity> CaseEntities { get; set; }
public virtual DbSet<EvidenceEntity> EvidenceEntities { get; set; }
public virtual DbSet<InvestigationObjective> InvestigationObjectives { get; set; }
public virtual DbSet<PatternMemoryEntity> PatternMemoryEntities { get; set; }
public virtual DbSet<RemediationEntity> RemediationEntities { get; set; }
public virtual DbSet<SignalEntity> SignalEntities { get; set; }
```

- SQL Server provider (`UseSqlServer`)
- `SqlVector<float>` for embeddings on `PatternMemoryEntity` (vector similarity search)
- FK relationships: `CaseEntity` 1→N `EvidenceEntity`, `PatternMemoryEntity`, `RemediationEntity`, `ArtifactEntity`, and 1→1 `InvestigationObjective` (which carries its own `SignalEntity` link)

### Entity Mappings (generated in `SentinelCore.CaseFlowEngine.DBEntities`)

| Entity | Table attribute | Key | Notable |
| -------- | ------- | ----- | --------- |
| `CaseEntity` | `CaseEntity` | `Id` (PK identity) | `CaseStatus`, `SignalEntity` FK, `OpenedAt`/`UpdatedAt`, `CaseTranscript` |
| `EvidenceEntity` | `EvidenceEntity` | `Id` (PK identity) | `ArtifactEntity` FK, content fields collected during investigation |
| `SignalEntity` | `SignalEntity` | `Id` (PK identity) | Signal text, source, and severity carried into the case |
| `InvestigationObjective` | `InvestigationObjective` | `Id` (PK identity) | Case objective; links the case to its `SignalEntity` |
| `PatternMemoryEntity` | `PatternMemoryEntity` | `Id` (PK identity) | `SignalEmbedding`, `SummaryEmbedding`, `FindingEmbedding`, `ConclusionEmbedding` (`SqlVector<float>`, max 1024) with text summaries |
| `RemediationEntity` | `RemediationEntity` | `Id` (PK identity) | Remediation actions attached to a case |
| `ArtifactEntity` | `ArtifactEntity` | `Id` (PK identity) | Artifacts recorded against evidence |

The generated source remains the schema authority; see the `Migrations/` folder for the migration history.

---

## 5. Repository Abstractions (from `SentinelCore.Contracts.Abstractions`)

| Interface | Purpose | Key Methods |
| ----------- | --------- | ------------- |
| `IEvidenceStore` | Evidence persistence | `AddAsync`, `GetByCaseIdAsync` |
| `ISignalRepository` | Signal persistence | `AddAsync`, and related query operations |
| `IPatternMemoryStore` | Cosine-similarity search | `SearchAsync(embedding, topK)`, `StoreAsync(caseId, summary, signalEmbedding, summaryEmbedding)`, `GetByCaseIdAsync(caseId)` |

The engine itself is the case repository: `ICaseFlowEngine` performs case creation and transition persistence directly against the `DbContext` factory; there is no separate `ICaseRepository` abstraction in the current contracts.

---

## 6. Implementation (`SentinelCore.CaseFlowEngine.CaseFlow.CaseFlowEngine`)

```csharp
public sealed class CaseFlowEngine : ICaseFlowEngine
{
    private readonly IDbContextFactory<SentinelCoreDBContext> _dbContextFactory;

    private static readonly Dictionary<int, HashSet<int>> AllowedTransitions = new()
    {
        [(int)CaseStatus.Open] = new() { Analysis, Cancelled },
        [(int)CaseStatus.Analysis] = new() { Investigation, AwaitingInput, Blocked, Cancelled },
        [(int)CaseStatus.Investigation] = new() { Review, AwaitingInput, Blocked, Escalated, Alerted, Cancelled },
        [(int)CaseStatus.Review] = new() { Complete, Investigation, AwaitingInput, Escalated, Cancelled },
        [(int)CaseStatus.AwaitingInput] = new() { Investigation, Escalated, Cancelled },
        [(int)CaseStatus.Escalated] = new() { Investigation, AwaitingInput, Blocked, Alerted, Cancelled },
        [(int)CaseStatus.Alerted] = new() { Escalated, Blocked, Cancelled },
        [(int)CaseStatus.Blocked] = new() { AwaitingInput, Escalated, Alerted, Cancelled },
        [(int)CaseStatus.Complete] = new() { Closed },
        [(int)CaseStatus.Cancelled] = new() { Closed },
        [(int)CaseStatus.Closed] = new()
    };

    public CaseFlowEngine(IDbContextFactory<SentinelCoreDBContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }

    public async Task AdvanceCaseAsync(int caseId, CaseStatus status, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        CaseEntity? entity = await db.CaseEntities.FindAsync(new object[] { caseId }, cancellationToken)
                ?? throw new KeyNotFoundException($"Case with ID '{caseId}' not found.");

        ValidateTransition((int)entity.CaseStatus, (int)status); // rejects illegal transitions

        entity.CaseStatus = status;
        entity.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync(cancellationToken);
    }

    public int CreateCase(Signal signal, CancellationToken cancellationToken = default)
    {
        // Signal first, then the case with Status = Open, one transaction.
    }
}
```

**Current implementation status:**

- Transition validation is implemented through the `AllowedTransitions` matrix above.
- Creation persists the signal and the open case in a single transaction and returns the case identifier.
- The engine, stores, and DI registrations follow the factory-per-operation lifetime (PL-7).

---

## 7. Safety Integration Status

Current case advancement is not integrated with the removed `ISafetyMiddleware`/`SafetyVerdict` design. Safety evaluation occurs in `TheCoreWorkflow` through `SafetyExecutor`; any future coupling between safety verdicts and case transitions requires an explicit design decision and tests.

---

## 8. Contracts & Invariants

| Invariant | Enforcement |
| ----------- | ------------- |
| Single source of truth for `CaseStatus` | Only `CaseFlowEngine.AdvanceCaseAsync` and `CreateCase`/`CreateCaseAsync` write case status |
| Atomic `Signal`+`Case` creation | The engine persists the signal and the open case in a single transaction |
| `CaseStatus` transitions validated | `AllowedTransitions` matrix enforced by `ValidateTransition` |
| Factory-per-operation context | All persistence consumers create one `SentinelCoreDBContext` per operation (PL-7) |
| Evidence always linked to its case | FK constraint in DB; `Evidence.CaseId` required |

---

## 9. Interaction Diagram (Logical)

```mermaid
sequenceDiagram
    participant Host
    participant CFE as CaseFlowEngine
    participant DB as SentinelCoreDBContext

    Host->>CFE: CreateCaseAsync(Signal)
    CFE->>DB: Add SignalEntity + CaseEntity, SaveChanges
    DB-->>CFE: CaseId
    CFE-->>Host: CaseId

    Host->>CFE: AdvanceCaseAsync(caseId, Analysis)
    CFE->>DB: Find case, ValidateTransition(Open → Analysis)
    DB-->>CFE: OK
    CFE-->>Host: OK

    Host->>CFE: AdvanceCaseAsync(caseId, Investigation)
    CFE->>DB: Find case, ValidateTransition(Analysis → Investigation)
    DB-->>CFE: OK
    CFE-->>Host: OK
```

Safety evaluation happens in the workflow (`SafetyExecutor`), not in the engine; coupling a safety verdict to case transitions would require an explicit design decision and tests.

---

## 10. Configuration (`SentinelCoreSettings`)

From `SentinelCore.Contracts.Contracts.SentinelCoreSettings`:

```csharp
public sealed class SentinelCoreSettings
{
    public OrchestrationType OrchestrationType { get; set; }
    public string? SqlConnectionString { get; set; }
    public IDictionary<ModelTier, ModelProfile> TierModels { get; set; }
    public RagSearchOptions? RagSearch { get; set; }
    public SafetyEngineSettings SafetyEngine { get; set; }
    public bool TraceEnabled { get; set; }
    public LogLevel TraceLogLevel { get; set; }
}
```

- `SqlConnectionString` → the case-flow database connection string; the WPF host sources it from the `SENTINEL_CORE` environment variable and passes it to `AddCaseFlowEngine(connectionString)`.
- `OrchestrationType` → selects `TheCoreWorkflow` or `CustomGroupWorkflow` via `IOrchestrationFactory`.

---

## 11. Open TODOs / Known Gaps

| Item | Location | Status |
| ------ | ---------- | -------- |
| `InvestigationObjective` contract compilation | `SentinelCore.Contracts.CaseFlow` | ❌ The class references `CaseStatus.Initialized`, which no longer exists; building Contracts fails until it is corrected |
| `IPatternMemoryStore.StoreAsync` implementation | `PatternMemoryStore` | ❌ Throws `NotImplementedException`; the previous implementation is commented out |
| `IPatternMemoryStore` native vector search | `PatternMemoryStore.SearchAsync` | Partial; current search loads entries and computes cosine similarity in memory |
| Transition audit log (immutable history) | New entity/table | ❌ Not designed |

---

## 12. Related Components

| Component | Relationship |
| ----------- | -------------- |
| `OrchestrationComponent.md` | `TheCoreWorkflow` executors call `ICaseFlowEngine` for case creation and advancement |
| `SafetyEngineComponent.md` | Safety evaluation is a workflow concern, not an engine concern |
| `MemoryLayerComponent.md` | Provides `IPatternMemoryStore` for pattern memory persistence/search |
| `PersistenceComponent.md` | Factory-based `DbContext` lifetimes and generated EF model source |

## Change Table

| Version | Date | Author | Change summary |
| --- | --- | --- | --- |
| 2.0.0 | unknown | unknown | Added current optional-module, factory-context, transition, and safety-boundary guidance; retained older API examples as historical reference. |
| 2.1.0 | unknown | Kyle Crowder | Aligned with source: replaced the fabricated `ISafetyMiddleware`/`ICaseRepository` engine sample with the real `IDbContextFactory` implementation and `AllowedTransitions` matrix; corrected `ICaseFlowEngine`, `CaseStatus` (11 states, `int` ids), `Case`, `Signal`, and `Evidence` shapes from source; documented the generated 7-DbSet context; updated invariants, TODOs, and the interaction diagram. |
