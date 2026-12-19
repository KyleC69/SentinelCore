// Solution: SentinelCore
// Project:   SentinelCore.RemoteKb
// File:         DomainKnowledgeStore.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Knowledge;
using SentinelCore.RemoteKb.DBEntities.Data.Entities;




namespace SentinelCore.RemoteKb.Persistence;





/// <summary>
///     EF Core implementation of <see cref="IDomainKnowledgeStore" /> over <c>REMOTEKB</c>.
/// </summary>
/// <remarks>
///     A locator store: it persists identity, publisher timestamp, retrieval URL and three embeddings per page,
///     and never a page body. Retrieval reads a projection rather than whole entities, because ranking only
///     needs the identifier, the URL and the three vectors — pulling the summary and keyword text for every
///     row to throw it away afterwards is the whole-table materialisation that makes
///     <c>PatternMemoryStore</c> costly.
///     <para>
///         Every incoming vector is dimension-checked before it reaches SQL Server. The database would accept a
///         wrong-width vector into a <c>vector(1024)</c> column only to fail unhelpfully, and the similarity
///         maths downstream would silently score the mismatch as zero. Failing loudly here is the point.
///     </para>
/// </remarks>
public sealed class DomainKnowledgeStore : IDomainKnowledgeStore
{

    private readonly IDbContextFactory<SentinelRAGDBContext> _dbContextFactory;
    private readonly ILogger<DomainKnowledgeStore> _logger;








    /// <summary>
    ///     Initializes a new instance of the <see cref="DomainKnowledgeStore" /> class.
    /// </summary>
    /// <param name="dbContextFactory">The context factory registered by <c>AddRemoteKb</c>.</param>
    /// <param name="logger">The logger.</param>
    /// <exception cref="ArgumentNullException">Thrown when any argument is <see langword="null" />.</exception>
    public DomainKnowledgeStore(IDbContextFactory<SentinelRAGDBContext> dbContextFactory, ILogger<DomainKnowledgeStore> logger)
    {
        ArgumentNullException.ThrowIfNull(dbContextFactory);
        ArgumentNullException.ThrowIfNull(logger);

        _dbContextFactory = dbContextFactory;
        _logger = logger;
    }








    /// <summary>
    ///     Counts the pages currently indexed in the knowledge table.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The total row count.</returns>
    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        await using SentinelRAGDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        return await db.DomainKnowledgePages.AsNoTracking().CountAsync(cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Deletes the page at the given retrieval URL. A blank or whitespace URL asks for nothing and
    ///     deletes nothing.
    /// </summary>
    /// <param name="pageUrl">The absolute page URL.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true" /> when a row was deleted; otherwise <see langword="false" />.</returns>
    public async Task<bool> DeleteByUrlAsync(string pageUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pageUrl))
        {
            return false;
        }

        await using SentinelRAGDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        int deleted = await db.DomainKnowledgePages.Where(x => x.PageUrl == pageUrl).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        if (deleted > 0)
        {
            _logger.LogDebug("Removed domain knowledge page {PageUrl} from the index.", pageUrl);
        }

        return deleted > 0;
    }








    /// <summary>
    ///     Retrieves the stored page at the given retrieval URL — the index lookup, not a document fetch:
    ///     the store holds identity, timestamps and vectors, never the page body.
    /// </summary>
    /// <param name="pageUrl">The absolute page URL.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The stored page, or <see langword="null" /> when no row carries that URL.</returns>
    public async Task<DomainKnowledgePage?> GetByUrlAsync(string pageUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pageUrl))
        {
            return null;
        }

        await using SentinelRAGDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        DomainKnowledgePageEntity? entity = await db.DomainKnowledgePages.AsNoTracking().FirstOrDefaultAsync(x => x.PageUrl == pageUrl, cancellationToken).ConfigureAwait(false);

        return entity is null ? null : ToContract(entity);
    }








    /// <summary>
    ///     Ranks stored pages by cosine similarity to the query embedding, reading each page's three
    ///     vectors in a projection and scoring the page by its best vector. Only pages with a positive
    ///     score are returned, ordered by score descending and then by URL.
    /// </summary>
    /// <param name="embedding">The query embedding vector.</param>
    /// <param name="maxResults">The maximum number of results to return; non-positive returns none.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Matching pages ordered by relevance descending, then by URL for a stable order.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="embedding" /> is not <see cref="DomainKnowledgeVector.Dimensions" />
    ///     components long.
    /// </exception>
    public async Task<IReadOnlyList<DomainKnowledgeMatch>> SearchAsync(float[] embedding, int maxResults = 5, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(embedding);

        if (!DomainKnowledgeVector.IsValidDimension(embedding))
        {
            throw new ArgumentException($"Query embedding must contain exactly {DomainKnowledgeVector.Dimensions} components, but contained {embedding.Length}.", nameof(embedding));
        }

        if (maxResults <= 0)
        {
            return [];
        }

        await using SentinelRAGDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        // Project only what ranking needs. The summary and keyword text are not read here: they are not used
        // for scoring and are not returned as bodies.
        List<Candidate> candidates = await db.DomainKnowledgePages.AsNoTracking()
                .Select(x => new Candidate
                {
                        DocumentId = x.DocumentId,
                        PageUrl = x.PageUrl,
                        DocLastUpdated = x.DocLastUpdated,
                        SummaryEmbedding = x.SummaryEmbedding,
                        HeadingEmbedding = x.HeadingEmbedding,
                        KeywordEmbedding = x.KeywordEmbedding
                })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        if (candidates.Count == 0)
        {
            return [];
        }

        List<DomainKnowledgeMatch> ranked = new(candidates.Count);

        foreach (Candidate candidate in candidates)
        {
            (double score, DomainKnowledgeMatchField field) = Score(candidate, embedding);

            if (score <= 0)
            {
                continue;
            }

            ranked.Add(new()
            {
                    DocumentId = candidate.DocumentId,
                    PageUrl = candidate.PageUrl,
                    DocLastUpdated = candidate.DocLastUpdated,
                    RelevanceScore = score,
                    MatchedOn = field
            });
        }

        return ranked.OrderByDescending(x => x.RelevanceScore).ThenBy(x => x.PageUrl, StringComparer.Ordinal).Take(maxResults).ToList();
    }








    /// <summary>
    ///     Inserts or updates the page keyed by its retrieval URL, so re-ingesting the same page is
    ///     idempotent: an existing row's values are overwritten in place and its identity is kept. Every
    ///     supplied vector is dimension-checked before it reaches SQL Server.
    /// </summary>
    /// <param name="page">The page to write; its <see cref="DomainKnowledgePage.DocumentId" /> is ignored on insert.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The stored page with its assigned <see cref="DomainKnowledgePage.DocumentId" />.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the page carries no URL or any supplied embedding is present but not
    ///     <see cref="DomainKnowledgeVector.Dimensions" /> components long.
    /// </exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page" /> is <see langword="null" />.</exception>
    public async Task<DomainKnowledgePage> UpsertAsync(DomainKnowledgePage page, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (string.IsNullOrWhiteSpace(page.PageUrl))
        {
            throw new ArgumentException("A knowledge page must carry a retrieval URL; it is the upsert key.", nameof(page));
        }

        ValidateVectors(page);

        await using SentinelRAGDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        DomainKnowledgePageEntity? existing = await db.DomainKnowledgePages.FirstOrDefaultAsync(x => x.PageUrl == page.PageUrl, cancellationToken).ConfigureAwait(false);

        DomainKnowledgePageEntity entity;

        if (existing is null)
        {
            entity = new();
            Apply(page, entity);
            _ = db.DomainKnowledgePages.Add(entity);
        }
        else
        {
            entity = existing;
            Apply(page, entity);
        }

        _ = await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ToContract(entity);
    }








    /// <summary>
    ///     Copies the contract values onto the entity.
    /// </summary>
    /// <param name="page">The source page.</param>
    /// <param name="entity">The target entity.</param>
    private static void Apply(DomainKnowledgePage page, DomainKnowledgePageEntity entity)
    {
        entity.SourceId = page.SourceId;
        entity.GeneratedSummary = page.GeneratedSummary;
        entity.SummaryEmbedding = ToVector(page.SummaryEmbedding);
        entity.Headings = page.Headings;
        entity.HeadingEmbedding = ToVector(page.HeadingEmbedding);
        entity.Keywords = page.Keywords;
        entity.KeywordEmbedding = ToVector(page.KeywordEmbedding);
        entity.DocLastUpdated = page.DocLastUpdated;
        entity.PageUrl = page.PageUrl;
    }








    /// <summary>
    ///     Computes cosine similarity between a stored vector and the query vector.
    /// </summary>
    /// <param name="stored">The stored vector, or <see langword="null" />.</param>
    /// <param name="query">The query vector.</param>
    /// <returns>The similarity in the range <c>-1</c> to <c>1</c>, or <c>0</c> when either vector is unusable.</returns>
    private static double DomainKnowledgeSimilarity(SqlVector<float>? stored, float[] query)
    {
        if (stored is null)
        {
            return 0;
        }

        ReadOnlyMemory<float> memory = stored.Value.Memory;

        if (memory.IsEmpty || memory.Length != query.Length)
        {
            return 0;
        }

        ReadOnlySpan<float> values = memory.Span;

        double dot = 0;
        double normA = 0;
        double normB = 0;

        for (int i = 0; i < values.Length; i++)
        {
            dot += values[i] * query[i];
            normA += values[i] * values[i];
            normB += query[i] * query[i];
        }

        double denominator = Math.Sqrt(normA) * Math.Sqrt(normB);

        return denominator <= double.Epsilon ? 0 : dot / denominator;
    }








    /// <summary>
    ///     Scores a candidate against all three of its vectors and reports the best one.
    /// </summary>
    /// <param name="candidate">The candidate row.</param>
    /// <param name="query">The query embedding.</param>
    /// <returns>The highest cosine similarity found, with the view that produced it.</returns>
    private static (double Score, DomainKnowledgeMatchField Field) Score(Candidate candidate, float[] query)
    {
        (double score, DomainKnowledgeMatchField field) = (DomainKnowledgeSimilarity(candidate.HeadingEmbedding, query), DomainKnowledgeMatchField.Headings);
        double keyword = DomainKnowledgeSimilarity(candidate.KeywordEmbedding, query);
        double summary = DomainKnowledgeSimilarity(candidate.SummaryEmbedding, query);

        if (keyword > score)
        {
            (score, field) = (keyword, DomainKnowledgeMatchField.Keywords);
        }

        if (summary > score)
        {
            (score, field) = (summary, DomainKnowledgeMatchField.Summary);
        }

        return (score, field);
    }








    /// <summary>
    ///     Converts a stored vector to a fresh array, leaving an absent one <see langword="null" />.
    /// </summary>
    /// <param name="vector">The stored vector, or <see langword="null" />.</param>
    /// <returns>A <see cref="float" /> array, or <see langword="null" />.</returns>
    private static float[]? ToArray(SqlVector<float>? vector)
    {
        if (vector is null)
        {
            return null;
        }

        ReadOnlyMemory<float> memory = vector.Value.Memory;

        return memory.IsEmpty ? null : memory.ToArray();
    }








    /// <summary>
    ///     Maps an entity to its contract form.
    /// </summary>
    /// <param name="entity">The source entity.</param>
    /// <returns>The contract page.</returns>
    private static DomainKnowledgePage ToContract(DomainKnowledgePageEntity entity)
    {
        return new()
        {
                DocumentId = entity.DocumentId,
                SourceId = entity.SourceId,
                GeneratedSummary = entity.GeneratedSummary,
                SummaryEmbedding = ToArray(entity.SummaryEmbedding),
                Headings = entity.Headings,
                HeadingEmbedding = ToArray(entity.HeadingEmbedding),
                Keywords = entity.Keywords,
                KeywordEmbedding = ToArray(entity.KeywordEmbedding),
                DocLastUpdated = entity.DocLastUpdated,
                PageUrl = entity.PageUrl
        };
    }








    /// <summary>
    ///     Wraps a non-empty vector, leaving an absent one <see langword="null" />.
    /// </summary>
    /// <param name="embedding">The vector, or <see langword="null" />.</param>
    /// <returns>A <see cref="SqlVector{T}" />, or <see langword="null" />.</returns>
    private static SqlVector<float>? ToVector(float[]? embedding)
    {
        return embedding is { Length: > 0 } ? new(embedding) : null;
    }








    /// <summary>
    ///     Rejects any vector whose width is not <see cref="DomainKnowledgeVector.Dimensions" />.
    /// </summary>
    /// <param name="page">The page about to be written.</param>
    /// <exception cref="ArgumentException">Thrown when a present vector has the wrong width.</exception>
    private static void ValidateVectors(DomainKnowledgePage page)
    {
        if (page.HeadingEmbedding is { } headings)
        {
            DomainKnowledgeVector.ThrowIfInvalidDimension(headings, $"{nameof(page)}.{nameof(page.HeadingEmbedding)}");
        }

        if (page.KeywordEmbedding is { } keywords)
        {
            DomainKnowledgeVector.ThrowIfInvalidDimension(keywords, $"{nameof(page)}.{nameof(page.KeywordEmbedding)}");
        }

        if (page.SummaryEmbedding is { } summary)
        {
            DomainKnowledgeVector.ThrowIfInvalidDimension(summary, $"{nameof(page)}.{nameof(page.SummaryEmbedding)}");
        }
    }








    /// <summary>
    ///     The projection used for ranking: identity, URL and the three vectors, nothing else.
    /// </summary>
    private sealed class Candidate
    {

        public DateTime? DocLastUpdated { get; init; }
        public int DocumentId { get; init; }

        public SqlVector<float>? HeadingEmbedding { get; init; }

        public SqlVector<float>? KeywordEmbedding { get; init; }

        public string? PageUrl { get; init; }

        public SqlVector<float>? SummaryEmbedding { get; init; }
    }
}
