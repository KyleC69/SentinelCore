---
title: "Persistence Component"
status: Active
component: Persistence
last_updated: 2026-11-29
version: v2.0
---

# SentinelCore Persistence Component

This document summarizes the persistence module and labels its older direct-context examples as non-authoritative.

## Current Implementation

- `SentinelCore.UI` opts into persistence with `AddCaseFlowEngine(connectionString)`, which registers `IDbContextFactory<SentinelCoreDBContext>` in the same call; `SentinelRAGDBContext` registration is currently commented out.
- Case-flow persistence services must inject `IDbContextFactory<SentinelCoreDBContext>`, create a context inside each operation, and dispose it before returning.
- `AddSentinelCore` registers no real persistence by default. The host calls `AddCaseFlowEngine` to replace the default case-flow services.
- `SentinelCoreDBContext` is the active case-flow context. Generated EF classes (EF Core Power Tools) and migrations remain the authoritative schema source.
- The active context exposes seven `DbSet`s: `ArtifactEntities`, `CaseEntities`, `EvidenceEntities`, `InvestigationObjectives`, `PatternMemoryEntities`, `RemediationEntities`, and `SignalEntities`.

Use this document when reviewing persistence registration, context lifetimes, EF mappings, or optional-module behavior.

## Historical and Model Reference

The sections below the current reference are legacy samples from earlier API revisions and are not authoritative.

### Project Context

**Project:** `SentinelCore.CaseFlowEngine`

**Namespaces:** `SentinelCore.CaseFlowEngine.DBEntities` (generated model), `SentinelCore.CaseFlowEngine.Persistence` (mappings, stores, design-time factory)

---

## Purpose

The Persistence component provides **SQL Server-backed data storage** for all case investigation artifacts. It uses Entity Framework Core, with SQL Server's native `vector` type available on the pattern-memory entity for embedding storage.

**Entities Persisted:**

- Cases (aggregate root)
- Signals (triggering events)
- Evidence and Artifacts (collected observations)
- Investigation Objectives (the case's structured objective)
- Pattern Memories (vector-embeddable summaries)
- Remediations (recommended actions)

---

## Architecture Position

```
┌─────────────────────────────────────────────────────────────────┐
│                    SentinelCore.CaseFlowEngine                   │
│  ┌───────────────────────────────────────────────────────────┐  │
│  │                  Persistence Component                     │  │
│  │  ┌─────────────────────────────────────────────────────┐  │  │
│  │  │           SentinelCoreDBContext                      │  │  │
│  │  │  DbSet<ArtifactEntity> ArtifactEntities             │  │  │
│  │  │  DbSet<CaseEntity> CaseEntities                     │  │  │
│  │  │  DbSet<EvidenceEntity> EvidenceEntities             │  │  │
│  │  │  DbSet<InvestigationObjective> InvestigationObjectives│  │  │
│  │  │  DbSet<PatternMemoryEntity> PatternMemoryEntities   │  │  │
│  │  │  DbSet<RemediationEntity> RemediationEntities       │  │  │
│  │  │  DbSet<SignalEntity> SignalEntities                 │  │  │
│  │  └─────────────────────────────────────────────────────┘  │  │
│  │                           │                                │  │
│  │                           ▼                                │  │
│  │  ┌─────────────────────────────────────────────────────┐  │  │
│  │  │           SQL Server Database                        │  │  │
│  │  │  - Tables with FK relationships                      │  │  │
│  │  │  - vector columns for pattern-memory embeddings     │  │  │
│  │  └─────────────────────────────────────────────────────┘  │  │
│  └───────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────┘
                              ▲
                              │ implements
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│                    SentinelCore.Contracts                        │
│  ┌───────────────────────────────────────────────────────────┐  │
│  │  Repository Abstractions                                   │  │
│  │  - IEvidenceStore                                          │  │
│  │  - ISignalRepository                                       │  │
│  │  - IPatternMemoryStore                                     │  │
│  └───────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────┘
```

The engine itself (`ICaseFlowEngine`) is the case repository; there is no separate `ICaseRepository` abstraction in the current contracts. A second context, `SentinelRAGDBContext` (with `Persistence/SentinelRAGDBContext.Functions.cs` and stored-procedure wrappers), exists for the remote knowledge base but its DI usage is commented out.

---

## Current Source Reference

The authoritative sources are the generated model and its consumers:

- `DBEntities/SentinelCoreDBContext.cs` — generated context with the seven `DbSet`s (EF Core Power Tools).
- `DBEntities/*.cs` — generated entities: `ArtifactEntity`, `CaseEntity`, `EvidenceEntity`, `InvestigationObjective`, `PatternMemoryEntity`, `RemediationEntity`, `SignalEntity`.
- `Persistence/*.cs` — mapping extensions (`CaseEntityExtensions`, `EvidenceMappingExtensions`, `SignalMappingExtensions`, `PatternMemoryMappingExtensions`, `RemediationEntityExtensions`), the stores and repository (`EvidenceStore`, `SignalRepository`, `PatternMemoryStore`), and `DesignTimeSentinelCoreDBContextFactory`.
- `Migrations/` — the migration history, including `patternmemupdate`, `Case objects defined`, and the artifact-entity addition.

### Notable generated shapes

| Entity | Table attribute | Key | Notable |
| -------- | ------- | ----- | --------- |
| `CaseEntity` | `CaseEntity` | `Id` (PK identity) | `CaseStatus`, `SignalEntity` FK, `OpenedAt`/`UpdatedAt`, `CaseTranscript` |
| `EvidenceEntity` | `EvidenceEntity` | `Id` (PK identity) | `ArtifactEntity` FK, observation, collector, confidence, source path and type |
| `SignalEntity` | `SignalEntity` | `Id` (PK identity) | Signal text, source, notes, original prompt |
| `InvestigationObjective` | `InvestigationObjective` | `Id` (PK identity) | Case objective; links the case to its `SignalEntity` |
| `PatternMemoryEntity` | `PatternMemoryEntity` | `Id` (PK identity) | `SignalEmbedding`, `SummaryEmbedding`, `FindingEmbedding`, `ConclusionEmbedding` (`SqlVector<float>?`, max 1024) with matching text summaries |
| `RemediationEntity` | `RemediationEntity` | `Id` (PK identity) | Remediation actions attached to a case |
| `ArtifactEntity` | `ArtifactEntity` | `Id` (PK identity) | Artifacts recorded against evidence |

The generated context also carries stored-procedure wrappers (`SentinelCoreDBContextProcedures`, `ISentinelCoreDBContextProcedures`).

## Factory-Based Context Lifetimes

Every persistence consumer creates one short-lived context per operation:

```csharp
public sealed class EvidenceStore : IEvidenceStore
{
    private readonly IDbContextFactory<SentinelCoreDBContext> _dbContextFactory;

    public async Task AddAsync(Evidence evidence, CancellationToken cancellationToken = default)
    {
        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        // map DTO -> entity, add, SaveChanges, dispose
    }
}
```

The factory is registered as a singleton by `AddDbContextFactory<SentinelCoreDBContext>` (or by the `AddCaseFlowEngine(connectionString)` overload), which makes transient consumers safe to resolve from any scope.

## DI Registration

**File:** `SentinelCore.CaseFlowEngine/Infrastructure/DependencyInjection/CaseFlowEngineBuilderExtensions.cs`

```csharp
public static IServiceCollection AddCaseFlowEngine(this IServiceCollection services)
{
    services.RemoveAll<ICaseFlowEngine>();
    services.AddTransient<ICaseFlowEngine, CaseFlow.CaseFlowEngine>();
    services.RemoveAll<IEvidenceStore>();
    services.AddTransient<IEvidenceStore, EvidenceStore>();
    services.RemoveAll<IPatternMemoryStore>();
    services.AddTransient<IPatternMemoryStore, PatternMemoryStore>();
    services.RemoveAll<ISignalRepository>();
    services.AddTransient<ISignalRepository, SignalRepository>();
    return services;
}

public static IServiceCollection AddCaseFlowEngine(this IServiceCollection services, string connectionString)
{
    services.AddDbContextFactory<SentinelCoreDBContext>(options => options.UseSqlServer(connectionString));
    return services.AddCaseFlowEngine();
}
```

- The empty overload reuses a host-registered context factory (PL-7 alignment is the host's responsibility).
- The connection-string overload registers the factory in the same call, so hosts never need to reference the EF context type.
- All persistence services are registered transient so they never capture scoped dependencies.

## Pattern-Lock Compliance

| Rule | Status | Notes |
| ------ | -------- | ------- |
| Abstractions in Contracts | ✅ | `IEvidenceStore`, `ISignalRepository`, `IPatternMemoryStore` |
| EF Core in CaseFlowEngine | ✅ | Implementation isolated to the case-flow project |
| Factory-per-operation contexts | ✅ | All consumers use `IDbContextFactory<T>` |
| Generated model is schema authority | ✅ | Migrations and `DBEntities/` are generated by EF Core Power Tools |

## Open Items / TODOs

| Item | Location | Status |
| ------ | ---------- | -------- |
| `IPatternMemoryStore.StoreAsync` implementation | `PatternMemoryStore` | ❌ Throws `NotImplementedException`; prior implementation commented out |
| In-memory cosine search | `PatternMemoryStore.SearchAsync` | ⚠️ Loads all entries and scores in memory; no `VECTOR_DISTANCE` push-down |
| Remote knowledge-base context | `SentinelRAGDBContext` | ⚠️ Context and procedures generated; DI usage commented out |
| Vector index creation | Migration/SQL | ⚠️ Manual SQL needed for native vector similarity |
| Soft delete / audit logging | Entities | ❌ Hard deletes only; not implemented |

## Related Documentation

| Document | Description |
| ---------- | ------------- |
| `CaseFlowEngineComponent.md` | Case lifecycle, engine implementation |
| `MemoryLayerComponent.md` | PatternMemoryStore, vector search |
| `ContractsComponent.md` | Repository abstractions, DTOs |
| `../architecture/pattern-lock.md` | Architectural constraints |

## Version History

| Version | Date | Author | Changes |
| --------- | ------ | -------- | --------- |
| v1.0 | 2025-07-18 | Kyle | Initial documentation from source code analysis |
| 2.0.0 | unknown | unknown | Added factory-based context and optional-module status; labeled earlier direct-context and entity examples as non-authoritative. |
| 2.1.0 | unknown | Kyle Crowder | Replaced the obsolete direct-context samples with the generated seven-DbSet model reference and current `AddCaseFlowEngine` DI registration; documented factory-per-operation lifetimes, pattern-memory embedding columns, real store shapes, and the current open-item list. |
