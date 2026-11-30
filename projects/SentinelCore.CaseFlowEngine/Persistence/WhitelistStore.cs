// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         WhitelistStore.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;



namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     Entity Framework Core implementation of <see cref="IWhitelistStore" />.
/// </summary>
/// <remarks>
///     Persistence follows the convention the other stores in this folder already use
///     (<see cref="PatternMemoryStore" />, <see cref="EvidenceStore" />, <see cref="SignalRepository" />): one
///     short-lived context per operation taken from the injected factory, never a stored context. Matching tries
///     the exact text fingerprint first and only then compares embeddings, so a verbatim repeat is cheap and
///     always wins over a fuzzy near-miss.
/// </remarks>
public sealed class WhitelistStore : IWhitelistStore
{
    private readonly IDbContextFactory<SentinelCoreDBContext> _dbContextFactory;





    /// <summary>
    ///     Initializes a new instance of the <see cref="WhitelistStore" /> class.
    /// </summary>
    /// <param name="dbContextFactory">
    ///     Factory that creates a short-lived <see cref="SentinelCoreDBContext" /> per operation.
    /// </param>
    public WhitelistStore(IDbContextFactory<SentinelCoreDBContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }





    /// <summary>
    ///     Lists every whitelist entry, newest first.
    /// </summary>
    public async Task<IReadOnlyList<SignalWhitelistEntry>> GetEntriesAsync(CancellationToken cancellationToken = default)
    {
        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        List<SignalWhitelistEntity> entities = await db.SignalWhitelistEntities!.AsNoTracking().OrderByDescending(e => e.AddedAt).ThenByDescending(e => e.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

        return entities.Select(ToEntry).ToList();
    }





    /// <summary>
    ///     Lists previously recorded signals that the operator may add to the whitelist, newest first.
    /// </summary>
    public async Task<IReadOnlyList<WhitelistCandidate>> GetCandidatesAsync(int maxResults = 250, CancellationToken cancellationToken = default)
    {
        if (maxResults <= 0)
        {
            return [];
        }

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        List<WhitelistCandidateRow> rows = await db.SignalEntities!.AsNoTracking()
                                                        .OrderByDescending(s => s.FirstSeen)
                                                        .ThenByDescending(s => s.Id)
                                                        .Take(maxResults)
                                                        .Select(s => new WhitelistCandidateRow
                                                        {
                                                                SignalEntityId = s.Id,
                                                                SignalId = s.SignalId,
                                                                SignalText = s.SignalText,
                                                                Source = s.Source,
                                                                FirstSeen = s.FirstSeen,
                                                                IsWhitelisted = s.IsWhitelisted
                                                        })
                                                        .ToListAsync(cancellationToken).ConfigureAwait(false);

        // The whitelist id is resolved from the entry table so the operator can see which entry owns a
        // candidate. Resolved in one query rather than a correlated subquery per row.
        HashSet<string> whitelistedHashes = await GetWhitelistedHashesAsync(db, cancellationToken).ConfigureAwait(false);

        List<WhitelistCandidate> candidates = new(rows.Count);
        foreach (WhitelistCandidateRow row in rows)
        {
            string hash = SignalTextFingerprint.Compute(row.SignalText);
            candidates.Add(new()
            {
                    SignalEntityId = row.SignalEntityId,
                    SignalId = row.SignalId,
                    SignalText = row.SignalText,
                    Source = row.Source,
                    FirstSeen = row.FirstSeen,
                    IsWhitelisted = row.IsWhitelisted || (!string.IsNullOrEmpty(hash) && whitelistedHashes.Contains(hash))
            });
        }

        return candidates;
    }





    /// <summary>
    ///     Adds a signal to the whitelist.
    /// </summary>
    public async Task<SignalWhitelistEntry> AddAsync(string signalText, string source, float[]? embedding, string embeddingModelId, string notes, string addedBy, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signalText);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        string hash = SignalTextFingerprint.Compute(signalText);

        SignalWhitelistEntity? existing = await db.SignalWhitelistEntities!.FirstOrDefaultAsync(e => e.SignalTextHash == hash, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            // Idempotent: re-adding a signal already on the whitelist refreshes the operator's notes.
            if (!string.IsNullOrWhiteSpace(notes))
            {
                existing.Notes = notes;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return ToEntry(existing);
        }

        SignalWhitelistEntity entity = new()
        {
                SignalText = signalText,
                SignalTextHash = hash,
                Source = source,
                Notes = notes,
                EmbeddingModelId = embeddingModelId,
                SignalEmbedding = embedding is { Length: > 0 } ? new SqlVector<float>(embedding) : null,
                AddedAt = DateTime.Now,
                AddedBy = addedBy
        };

        db.SignalWhitelistEntities!.Add(entity);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await ApplyWhitelistedFlagAsync(db, hash, true, cancellationToken).ConfigureAwait(false);

        return ToEntry(entity);
    }





    /// <summary>
    ///     Removes a signal from the whitelist and clears the whitelisted flag on any matching signal record.
    /// </summary>
    public async Task<bool> RemoveAsync(int signalWhitelistId, CancellationToken cancellationToken = default)
    {
        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        SignalWhitelistEntity? entity = await db.SignalWhitelistEntities!.FirstOrDefaultAsync(e => e.SignalWhitelistId == signalWhitelistId, cancellationToken).ConfigureAwait(false);
        if (entity is null)
        {
            return false;
        }

        db.SignalWhitelistEntities!.Remove(entity);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await ApplyWhitelistedFlagAsync(db, entity.SignalTextHash, false, cancellationToken).ConfigureAwait(false);

        return true;
    }





    /// <summary>
    ///     Determines whether the supplied signal is on the whitelist.
    /// </summary>
    public async Task<WhitelistMatch?> FindMatchAsync(string signalText, float[]? embedding, string embeddingModelId, double similarityThreshold, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(signalText))
        {
            return null;
        }

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        // Exact match first: a verbatim repeat is unambiguous and must not depend on an embedding round-trip.
        string hash = SignalTextFingerprint.Compute(signalText);
        if (!string.IsNullOrEmpty(hash))
        {
            SignalWhitelistEntity? exact = await db.SignalWhitelistEntities!.AsNoTracking().FirstOrDefaultAsync(e => e.SignalTextHash == hash, cancellationToken).ConfigureAwait(false);
            if (exact is not null)
            {
                return ToMatch(exact, 1.0, WhitelistMatchKind.ExactText);
            }
        }

        if (embedding is not { Length: > 0 } || string.IsNullOrWhiteSpace(embeddingModelId))
        {
            return null;
        }

        // Only entries produced by the same model are comparable; vectors from another model are meaningless.
        List<SignalWhitelistEntity> comparable = await db.SignalWhitelistEntities!.AsNoTracking()
                                                              .Where(e => e.EmbeddingModelId == embeddingModelId && e.SignalEmbedding != null)
                                                              .ToListAsync(cancellationToken).ConfigureAwait(false);

        SignalWhitelistEntity? best = null;
        double bestScore = 0;

        foreach (SignalWhitelistEntity candidate in comparable)
        {
            if (candidate.SignalEmbedding is null)
            {
                continue;
            }

            float[] stored = candidate.SignalEmbedding.Value.Memory.ToArray();

            double score = VectorMath.CosineSimilarity(embedding, stored);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best is not null && bestScore >= similarityThreshold ? ToMatch(best, bestScore, WhitelistMatchKind.Embedding) : null;
    }





    /// <summary>
    ///     Records a suppression: the audit trail an operator sees for a signal that was logged but not investigated.
    /// </summary>
    public async Task<SignalWhitelistHit> RecordHitAsync(WhitelistMatch match, string signalText, string source, string embeddingModelId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(match);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        SignalWhitelistHitEntity hit = new()
        {
                SignalWhitelistId = match.SignalWhitelistId,
                SignalText = signalText,
                Source = source,
                MatchScore = match.Score,
                MatchKind = match.MatchKind,
                EmbeddingModelId = embeddingModelId,
                DetectedAt = DateTime.Now
        };

        db.SignalWhitelistHitEntities!.Add(hit);

        SignalWhitelistEntity? entry = await db.SignalWhitelistEntities!.FirstOrDefaultAsync(e => e.SignalWhitelistId == match.SignalWhitelistId, cancellationToken).ConfigureAwait(false);
        if (entry is not null)
        {
            entry.HitCount += 1;
            entry.LastHitAt = hit.DetectedAt;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ToHit(hit);
    }





    /// <summary>
    ///     Flags or unflags every persisted signal whose text fingerprint matches the supplied hash.
    /// </summary>
    /// <param name="db">The active context.</param>
    /// <param name="hash">The fingerprint to match.</param>
    /// <param name="isWhitelisted">The flag value to apply.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    private static async Task ApplyWhitelistedFlagAsync(SentinelCoreDBContext db, string hash, bool isWhitelisted, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(hash))
        {
            return;
        }

        List<SignalEntity> matching = await db.SignalEntities!.Where(s => s.SignalTextHash == hash).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (matching.Count == 0)
        {
            return;
        }

        foreach (SignalEntity signal in matching)
        {
            signal.IsWhitelisted = isWhitelisted;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }





    /// <summary>
    ///     Reads the fingerprints of every whitelist entry.
    /// </summary>
    /// <param name="db">The active context.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The set of whitelisted fingerprints.</returns>
    private static async Task<HashSet<string>> GetWhitelistedHashesAsync(SentinelCoreDBContext db, CancellationToken cancellationToken)
    {
        List<string> hashes = await db.SignalWhitelistEntities!.AsNoTracking()
                                      .Where(e => e.SignalTextHash != null && e.SignalTextHash != string.Empty)
                                      .Select(e => e.SignalTextHash)
                                      .ToListAsync(cancellationToken).ConfigureAwait(false);

        return [.. hashes];
    }





    /// <summary>
    ///     Maps a whitelist entity to its contract representation.
    /// </summary>
    /// <param name="entity">The entity to map.</param>
    /// <returns>The mapped whitelist entry.</returns>
    private static SignalWhitelistEntry ToEntry(SignalWhitelistEntity entity)
    {
        return new()
        {
                Id = entity.Id,
                SignalWhitelistId = entity.SignalWhitelistId,
                SignalText = entity.SignalText,
                Source = entity.Source,
                Notes = entity.Notes,
                EmbeddingModelId = entity.EmbeddingModelId,
                AddedAt = entity.AddedAt,
                AddedBy = entity.AddedBy,
                HitCount = entity.HitCount,
                LastHitAt = entity.LastHitAt
        };
    }





    /// <summary>
    ///     Maps a whitelist entity and a score to a match contract object.
    /// </summary>
    /// <param name="entity">The matched entity.</param>
    /// <param name="score">The similarity score.</param>
    /// <param name="kind">How the match was determined.</param>
    /// <returns>The mapped match.</returns>
    private static WhitelistMatch ToMatch(SignalWhitelistEntity entity, double score, WhitelistMatchKind kind)
    {
        return new()
        {
                Id = entity.Id,
                SignalWhitelistId = entity.SignalWhitelistId,
                SignalText = entity.SignalText,
                Source = entity.Source,
                Score = score,
                MatchKind = kind
        };
    }





    /// <summary>
    ///     Maps a hit entity to its contract representation.
    /// </summary>
    /// <param name="entity">The entity to map.</param>
    /// <returns>The mapped hit.</returns>
    private static SignalWhitelistHit ToHit(SignalWhitelistHitEntity entity)
    {
        return new()
        {
                Id = entity.Id,
                SignalWhitelistId = entity.SignalWhitelistId,
                SignalText = entity.SignalText,
                Source = entity.Source,
                MatchScore = entity.MatchScore,
                MatchKind = entity.MatchKind,
                EmbeddingModelId = entity.EmbeddingModelId,
                DetectedAt = entity.DetectedAt
        };
    }





    /// <summary>
    ///     Projection shape for candidate queries, kept private to this store.
    /// </summary>
    private sealed class WhitelistCandidateRow
    {
        public int SignalEntityId { get; init; }
        public int SignalId { get; init; }
        public string SignalText { get; init; } = string.Empty;
        public string Source { get; init; } = string.Empty;
        public DateTime FirstSeen { get; init; }
        public bool IsWhitelisted { get; init; }
    }

}
