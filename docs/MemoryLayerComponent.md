---
title: "Memory Layer Component"
status: Active
component: MemoryLayer
last_updated: 2026-11-29
version: v1.1
---

# SentinelCore Memory Layer Component

This document records the pattern-memory implementation and its incomplete integration points.

## Current Implementation

- `IPatternMemoryStore` and `PatternMemoryResult` define the cross-layer memory contract.
- The case-flow module contains an EF-backed `PatternMemoryStore`; `SemanticPatternMatcher` provides the orchestration-side search/matching surface.
- `SentinelAgentFactory.AddPresetContextProviders` currently leaves pattern-memory injection disabled, so past patterns are not injected into agent context by default.
- `PatternMemoryStore.SearchAsync` loads matching rows and computes cosine similarity in memory; native SQL `VECTOR_DISTANCE` push-down is not implemented. The search path must be evaluated as an in-progress implementation; do not assume automatic learning after case closure.
- `StoreAsync` throws `NotImplementedException` — the prior EF-backed implementation remains in the file, commented out.

Use this document when changing pattern persistence, matching, embeddings, or the Core agent's context-enrichment pipeline.

## Historical Reference

The sections below describe the target end-to-end pattern-memory design. They are not evidence that injection, embedding generation, and similarity search are fully active today.

---

## Architecture Position

```
┌─────────────────────────────────────────────────────────────────┐
│                    SentinelCore.CaseFlowEngine                   │
│  ┌───────────────────────────────────────────────────────────┐  │
│  │                  Memory Layer Component                    │  │
│  │  ┌──────────────────┐    ┌────────────────────────────┐   │  │
│  │  │ IPatternMemoryStore│◀──│ PatternMemoryEntity        │   │  │
│  │  │ (Abstraction)     │    │ (EF Core Entity)           │   │  │
│  │  │  - SearchAsync    │    │  - SignalEmbedding:        │   │  │
│  │  │  - StoreAsync     │    │    SqlVector<float>(1536)  │   │  │
│  │  │  - GetByCaseIdAsync│   │  - SummaryEmbedding:       │   │  │
│  │  └────────┬──────────┘    │    SqlVector<float>(1536)  │   │  │
│  │           │               └──────────────┬─────────────┘   │  │
│  │           │                              │                 │  │
│  │           ▼                              ▼                 │  │
│  │  ┌────────────────────────────────────────────────────┐   │  │
│  │  │           SentinelCoreDbContext                     │   │  │
│  │  │  DbSet<PatternMemoryEntity> PatternMemories        │   │  │
│  │  │  SQL Server + SqlVector<float> for vector search   │   │  │
│  │  └────────────────────────────────────────────────────┘   │  │
│  └───────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────┘
                              ▲
                              │ implements
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│                    SentinelCore.Contracts                        │
│  ┌───────────────────────────────────────────────────────────┐  │
│  │  IPatternMemoryStore (Abstraction)                         │  │
│  │  - SearchAsync(embedding, topK, threshold)                 │  │
│  │  - StoreAsync(PatternMemory)                               │  │
│  │  - GetByCaseIdAsync(caseId)                                │  │
│  └───────────────────────────────────────────────────────────┘  │
│  ┌───────────────────────────────────────────────────────────┐  │
│  │  PatternMemory (DTO)                                       │  │
│  │  - Case, CaseId, Id, PatternId                             │  │
│  │  - SignalEmbedding: ReadOnlyMemory<float>                  │  │
│  │  - SummaryEmbedding: ReadOnlyMemory<float>                 │  │
│  │  - Timestamp                                               │  │
│  └───────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────┘
                              ▲
                              │ consumed by
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│                    SentinelCore.Orchestrations                   │
│  ┌───────────────────────────────────────────────────────────┐  │
│  │  PatternMemoryInjector (MessageAIContextProvider)         │  │
│  │  - Injects pattern context into Core agent messages       │  │
│  │  - Uses IPatternMemoryStore.SearchAsync                   │  │
│  └───────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────┘
```

---

## 1. Abstractions (Contracts)

### IPatternMemoryStore

**File:** `SentinelCore.Contracts/Abstractions/IPatternMemoryStore.cs`

```csharp
public interface IPatternMemoryStore
{
    /// <summary>
    ///     Retrieves pattern memory entries associated with a specific case.
    /// </summary>
    Task<IReadOnlyList<PatternMemoryResult>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Searches pattern memory entries by cosine similarity to the provided embedding.
    /// </summary>
    Task<IReadOnlyList<PatternMemoryResult>> SearchAsync(float[] embedding, int topK = 10, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Stores a pattern memory entry.
    /// </summary>
    Task StoreAsync(string caseId, string summary, float[] signalEmbedding, float[] summaryEmbedding, CancellationToken cancellationToken = default);
}
```

### PatternMemoryResult (DTO)

**File:** `SentinelCore.Contracts/Abstractions/PatternMemoryResult.cs`

```csharp
public sealed class PatternMemoryResult
{
    public int CaseId { get; init; }
    public int PatternId { get; init; }
    public float[]? SignalEmbedding { get; init; }
    public string Summary { get; init; } = string.Empty;
    public float[]? SummaryEmbedding { get; init; }
    public DateTime Timestamp { get; init; }
}
```

**Key Design Decisions:**

- **Result DTO**: queries return `PatternMemoryResult`, a clean DTO without EF Core persistence attributes
- **Float arrays**: embeddings are exchanged as `float[]`; the entity stores them as `SqlVector<float>`
- **Numeric keys**: `CaseId` and `PatternId` are integers matching the database identity keys

---

## 2. Persistence Implementation (CaseFlowEngine)

### PatternMemoryEntity (EF Core Entity)

**File:** `SentinelCore.CaseFlowEngine/Persistence/PatternMemoryEntity.cs`

```csharp
public class PatternMemoryEntity
{
    public int Id { get; set; }

    public string PatternId { get; set; } = string.Empty;
    public string CaseId { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }

    /// <summary>Vector embedding of the initiating signal (1536 dimensions).</summary>
    public SqlVector<float> SignalEmbedding { get; set; } = new SqlVector<float>(1536);

    /// <summary>Vector embedding of the investigation summary (1536 dimensions).</summary>
    public SqlVector<float> SummaryEmbedding { get; set; } = new SqlVector<float>(1536);

    // Navigation
    public int CaseEntityId { get; set; }
    public CaseEntity Case { get; set; } = null!;
}
```

**Key Points:**

- `SqlVector<float>(1536)` — SQL Server vector type for native vector similarity search
- Fixed 1536 dimensions — must match embedding model output
- FK to `CaseEntity` — enables case-to-pattern navigation

### SentinelCoreDbContext Configuration

**File:** `SentinelCore.CaseFlowEngine/Persistence/SentinelCoreDbContext.cs`

```csharp
public class SentinelCoreDbContext : DbContext
{
    public DbSet<PatternMemoryEntity> PatternMemories { get; set; } = null!;
    // ... other DbSets

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // PatternMemoryEntity configuration
        modelBuilder.Entity<PatternMemoryEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.PatternId).IsUnique();
            entity.HasIndex(e => e.CaseId);

            // Vector columns configured for SQL Server vector search
            entity.Property(e => e.SignalEmbedding)
                .HasColumnType("vector(1536)");
            entity.Property(e => e.SummaryEmbedding)
                .HasColumnType("vector(1536)");

            entity.HasOne(e => e.Case)
                .WithMany(c => c.PatternMemories)
                .HasForeignKey(e => e.CaseEntityId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
```

**Vector Search Capability:**

```sql
-- SQL Server vector similarity search (cosine distance)
SELECT TOP (@topK) *
FROM PatternMemories
WHERE VectorDistance('cosine', SignalEmbedding, @queryEmbedding) < @threshold
ORDER BY VectorDistance('cosine', SignalEmbedding, @queryEmbedding);
```

---

## 3. PatternMemoryInjector (Orchestrations Integration)

**File:** `SentinelCore.Orchestrations/Agents/Middleware/PatternMemoryInjector.cs`

```csharp
public sealed class PatternMemoryInjector : MessageAIContextProvider
{
    private readonly IPatternMemoryStore _patternMemoryStore;
    private readonly ILogger<PatternMemoryInjector> _logger;

    public PatternMemoryInjector(
        IPatternMemoryStore patternMemoryStore,
        ILogger<PatternMemoryInjector> logger)
    {
        _patternMemoryStore = patternMemoryStore;
        _logger = logger;
    }

    protected override async ValueTask<IEnumerable<AIContext>> GetContextAsync(
        IEnumerable<ChatMessage> messages,
        CancellationToken cancellationToken = default)
    {
        // Extract the latest user message as query
        var lastUserMessage = messages.LastOrDefault(m => m.Role == ChatRole.User);
        if (lastUserMessage is null)
            return [];

        // Generate embedding for the query (would use embedding service)
        // For now, placeholder - actual embedding generation happens elsewhere
        var queryEmbedding = GenerateEmbedding(lastUserMessage.Text);

        // Search for similar patterns
        var patterns = await _patternMemoryStore.SearchAsync(
            queryEmbedding,
            topK: 3,
            threshold: 0.75f,
            cancellationToken);

        if (patterns.Count == 0)
            return [];

        // Build context message with pattern summaries
        var contextBuilder = new StringBuilder();
        contextBuilder.AppendLine("## Relevant Historical Patterns");
        contextBuilder.AppendLine("The following patterns from past investigations may be relevant:");

        foreach (var pattern in patterns)
        {
            contextBuilder.AppendLine($"- Pattern {pattern.PatternId}: Case {pattern.CaseId}");
            if (pattern.Case?.Resolution != null)
            {
                contextBuilder.AppendLine($"  Resolution: {pattern.Case.Resolution.Notes}");
            }
        }

        return [new AIContext(contextBuilder.ToString())];
    }
}
```

**Integration Point:** Registered in `AgentBuilder` for `AgentRole.Core` only:

```csharp
// In AgentBuilder.Build()
if (spec.Role == AgentRole.Core)
{
    var patternInjector = services.GetRequiredService<PatternMemoryInjector>();
    agent = agent.WithMiddleware(patternInjector);
}
```

---

## 4. Data Flow

### Store Pattern (After Case Resolution)

```
CaseFlowEngine.AdvanceCaseAsync(caseId, CaseStatus.Resolved)
    │
    ▼
Generate embeddings for:
  - Case.InitiatingSignal.SignalText → SignalEmbedding
  - Case.Resolution.Notes → SummaryEmbedding
    │
    ▼
Create PatternMemory DTO
    │
    ▼
IPatternMemoryStore.StoreAsync(patternMemory)
    │
    ▼
EF Core: INSERT INTO PatternMemories (PatternId, CaseId, SignalEmbedding, SummaryEmbedding)
```

### Search Patterns (During Core Agent Reasoning)

```
Core Agent receives new signal
    │
    ▼
PatternMemoryInjector.GetContextAsync(messages)
    │
    ▼
Extract last user message → Generate embedding
    │
    ▼
IPatternMemoryStore.SearchAsync(embedding, topK: 3, threshold: 0.75)
    │
    ▼
SQL Server: VectorDistance('cosine', SignalEmbedding, @query) < 0.75
    │
    ▼
Return top 3 PatternMemory DTOs
    │
    ▼
Inject as AIContext into Core agent's message history
    │
    ▼
Core agent reasons with historical pattern context
```

---

## 5. Embedding Generation (External Dependency)

**Not implemented in this component** — requires an embedding service.

### Expected Interface

```csharp
public interface IEmbeddingService
{
    Task<ReadOnlyMemory<float>> GenerateEmbeddingAsync(string text, CancellationToken ct = default);
    Task<ReadOnlyMemory<float>[]> GenerateEmbeddingsAsync(IEnumerable<string> texts, CancellationToken ct = default);
}
```

### Integration Points Needed

| Location | Purpose |
| ---------- | --------- |
| `CaseFlowEngine.AdvanceCaseAsync` | Generate embeddings when storing pattern |
| `PatternMemoryInjector.GetContextAsync` | Generate embedding for query signal |
| DI Registration | Register embedding service (Ollama, OpenAI, etc.) |

### Recommended Models (1536 dims)

| Model | Dimensions | Provider |
| ------- | ------------ | ---------- |
| `text-embedding-3-small` | 1536 | OpenAI |
| `text-embedding-ada-002` | 1536 | OpenAI |
| `all-MiniLM-L6-v2` | 384 | SentenceTransformers (needs dimension adjustment) |
| `nomic-embed-text` | 768 | Ollama (needs dimension adjustment) |

---

## 6. Pattern-Lock Compliance

| Rule | Status | Notes |
| ------ | -------- | ------- |
| Abstraction in Contracts | ✅ | `IPatternMemoryStore`, `PatternMemoryResult` DTO |
| Implementation in CaseFlowEngine | ✅ | EF Core entity + DbContext factory |
| Vector-capable storage | ✅ | `SqlVector<float>?` columns (max 1024) on `PatternMemoryEntity` |
| Core agent integration | ⚠️ | `PatternMemoryInjector` middleware exists but injection is commented out in `AddPresetContextProviders` |
| Two-embedding design (signal + summary) | ✅ | Plus finding and conclusion embedding columns |
| Embedding service abstraction | ❌ | Not yet defined in Contracts |

---

## 7. Open Items / TODOs

| Item | Location | Status |
| ------ | ---------- | -------- |
| `IEmbeddingService` abstraction | Contracts | ❌ Not defined |
| `PatternMemoryStore.StoreAsync` implementation | CaseFlowEngine | ❌ NotImplementedException; prior implementation commented out |
| Embedding generation in `PatternMemoryInjector` | Orchestrations | ⚠️ Placeholder |
| Native SQL vector search | `PatternMemoryStore.SearchAsync` | ⚠️ In-memory cosine similarity today; `VECTOR_DISTANCE` push-down not implemented |
| Injection re-enablement | `SentinelAgentFactory.AddPresetContextProviders` | ❌ Commented out until pattern memory is stable |
| Pattern memory TTL/cleanup | Store implementation | ❌ Not implemented |

---

## 8. Related Documentation

| Document | Description |
| ---------- | ------------- |
| `CaseFlowEngineComponent.md` | Case lifecycle, AdvanceCaseAsync, pattern storage trigger |
| `DynamicAgentsComponent.md` | Core agent construction, PatternMemoryInjector middleware |
| `PersistenceComponent.md` | SentinelCoreDBContext, all entities, SQL Server config |
| `ContractsComponent.md` | IPatternMemoryStore, abstractions |

---

## Version History

| Version | Date | Author | Changes |
| --------- | ------ | -------- | --------- |
| v1.0 | 2025-07-18 | Kyle | Initial documentation from source code analysis |
| 2.0.0 | unknown | unknown | Added current implementation caveats for disabled injection, incomplete storage, and non-authoritative target-design sections. |
| 1.1 | unknown | Kyle Crowder | Aligned with source: `PatternMemoryResult` DTO replaces the `PatternMemory` record, `IPatternMemoryStore` signatures updated to float arrays, pattern-memory embedding columns documented as stored in detail, and the open-item list refreshed to the current store/injection state. |
