# Memory and Knowledge Layer Design

## Scope

SentinelCore has three distinct memory/knowledge mechanisms. They must not be collapsed into one cache:

1. **RAG knowledge index** - documents available to agent reasoning.
2. **Pattern memory** - stored summaries and embeddings linked to prior cases.
3. **Signal whitelist** - operator-declared benign signals and suppression audit.

## RAG knowledge

`RagSearchService` owns an in-memory list of `RagSearchResult` items. It supports:

- document indexing by id;
- id replacement;
- keyword/fuzzy relevance scoring;
- title-weighted matching;
- top-K search;
- configurable relevance threshold and query keywords.

It does not persist across process restart. `SearchByEmbeddingAsync` is only a placeholder and returns no results even when `VectorSearchEnabled` is set.

### Context injection

`RagContextInjector` is intended to turn search results into MAF context. Both context and message-provider methods currently delegate to the base provider and inject nothing. The current working research path is direct agent tooling such as the local Microsoft Learn search/fetch functions.

### RAG configuration

`RagSearchOptions` controls:

- global enablement;
- automatic relevance decision;
- maximum result/context size;
- relevance threshold/keywords;
- on-demand tool enablement;
- context-injector enablement;
- vector-search capability.

Option definitions do not establish that every feature is wired. Current auto-injection and vector search are explicitly incomplete.

## Pattern memory

Pattern memory has two distinct roles in the design. They are related, but they are not the same component or the same availability guarantee:

1. **Local case-pattern store** - case-linked summaries and embeddings persisted in the installation's SQL database. Its intended use is to find similar resolved cases and reduce repeated investigation.
2. **Community-curated resolution library** - a distributive, shared collection of reviewed resolutions that SentinelCore installations could reuse. Its goal is to reduce cold-start effort and let validated investigative knowledge benefit multiple installations.

The second role is design intent only. The repository has no community service, synchronization protocol, curation workflow, or shared-library integration. Do not treat local SQL entries as community-shared data.

### Local case-pattern store

The local store is defined by the `IPatternMemoryStore` abstraction in contracts and the `PatternMemoryEntity` EF entity. The entity retains:

- a numeric case id;
- summary and conclusion text;
- four embedding vectors — signal, summary, conclusion, and finding — each a SQL `vector(1024)` column;
- an identity drawn from the dedicated SQL sequence `dbo.PatternMem_seq`.

No concrete store implementation exists in the current codebase (`PatternMemoryStore` and its mapping extensions were removed during the persistence rework), so embedding storage and retrieval are design intent, not current behaviour. A signal-embedding backfill service exists and writes signal embeddings to the `Signals` table, not pattern memory.

```mermaid
flowchart LR
    S["Completed case summary"] --> E["Embedding provider"]
    E --> P["IPatternMemoryStore"]
    Q["New signal embedding"] --> P
    P --> R["Cosine-ranked prior cases"]
    R --> A["Adversarial verification"]
    A -->|accepted| C["Context for current case"]
    A -->|near miss/rejected| I["Investigate normally"]
```

The embedding store, adversarial verification, and pattern-reuse stages are target design, not current active behavior.

### Current implementation state

- `IPatternMemoryStore` and the storage entity exist; no concrete store implementation is registered, and no embedding query runs today.
- `SemanticPatternMatcher.SearchAsync` returns an empty result; keyword extraction exists but no store query.
- `SemanticPatternMatcher.SearchByEmbeddingAsync` would delegate to `IPatternMemoryStore.SearchAsync` and assigns a placeholder relevance score; without a store implementation it is not operative.
- `PatternMemoryInjector` does not extract a prompt, call the matcher, or inject context.
- `PatternCheckExecutor` exists and is registered, but is not wired into the connected workflow graph.
- `SignalEmbeddingBackfillService` backfills signal embeddings into the `Signals` table.
- The Core preset's pattern-memory provider is intentionally disabled in `SentinelAgentFactory` until stable.
- No community-shared resolution library or cross-installation distribution mechanism is implemented.

Pattern memory must not be documented as influencing an investigation today.

## Signal whitelist

The whitelist is being reworked. Its persistence and executor exist; the matching path does not run today.

### Current storage and contract

Whitelist entries are `SignalWhitelistEntity` rows in the case database:

- integer id and integer `SignalId` foreign key into the Signals table;
- entry and editor audit columns (`Created`/`CreatedBy`, `Updated`/`UpdatedBy`);
- hit statistics on the entry — `HitCount` and `LastHit` — replacing the former separate whitelist-hit table;
- `IsActive` for deactivate-only curation (nothing is ever deleted);
- `Notes` for the operator's record.

`WhitelistMatch` is the match DTO (entry id, score, source); `WhitelistEntryItem` is the listing DTO.

### Matching design

1. Only messages stamped `ChatType.Investigation` are candidates.
2. The store tries the exact verbatim-text fingerprint first, then compares embeddings.
3. The embedding comes from the configured embedding model card through `ISignalEmbedder` (`ModelCardSignalEmbedder`), and only entries comparable under the same model apply.
4. A match above the configured threshold suppresses the signal; suppression is recorded and the operator receives a visible notice; no case is opened.
5. A conversational message is never suppressed.

The signal-embedding backfill service keeps `Signals` embeddings current for this comparison.

### Current implementation state

- `WhiteListExecutor` implements the executor semantics above (suppress, notice, halt) and is constructed by the executor factory, but it is **not wired into the connected `TheCoreWorkflow` graph**, so no signal is actually whitelisted at runtime today.
- `WhitelistStore.FindMatchAsync` — the matching path — throws `NotImplementedException`.
- `WhitelistStore.GetEntriesAsync` — the operator listing path — is an unimplemented seam that returns no entries.
- `DeactivateWhitelistEntryAsync` is implemented.
- `WhitelistAdminService` mediates the UI (Signal Whitelist page) and depends on the store's incomplete retrieval and match methods.

### Failure policy

The whitelist intentionally fails open by design:

- embedding failure returns no vector;
- store failures pass the signal through;
- disabled whitelist passes the signal through;
- an exact match can still work without an embedding.

This contrasts with provenance and safety, which fail closed.

### Operator administration

`WhitelistAdminService` mediates UI curation on the Signal Whitelist page: it lists prior signals and entries, adds a candidate, and deactivates entries. Its retrieval path is subject to the store's unimplemented seams above, and the page is a lifecycle view for an inactive gate until the store match and executor wiring land.

## Design invariants

- Verbatim `SignalText` is the audit source; model-generated summaries do not replace it.
- Embeddings are provider/model-specific and comparable only by matching model id.
- Embedding generation is a separate boundary (`ISignalEmbedder`) from storage.
- Whitelist matching is global to the platform rather than scoped by agent/source.
- Pattern reuse requires independent verification before influencing an outcome.
- RAG context must retain source information so generated conclusions can be traced.

## Change table

| Version | Date | Author | Change summary |
| ------- | ---- | ------ | -------------- |
| 1.0.0 | unknown | KyleC69 | Initial version |
| 1.1.0 | unknown | KyleC69 | Rewrote the whitelist section for the reworked storage (entry-level hit statistics, WhitelistMatch/WhitelistEntryItem DTOs, unimplemented match/list seams, executor registered but not wired); updated pattern memory to the removed-store state, four SQL vector(1024) columns, and the signal embedding backfill |

