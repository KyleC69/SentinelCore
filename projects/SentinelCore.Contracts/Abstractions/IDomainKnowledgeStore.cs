// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         IDomainKnowledgeStore.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Knowledge;




namespace SentinelCore.Contracts.Abstractions;





/// <summary>
///     Reads and writes the domain knowledge index.
/// </summary>
/// <remarks>
///     The store is deliberately free of any model dependency: callers supply vectors they have already
///     produced, exactly as <see cref="IWhitelistStore" /> does. Embedding generation is the caller's seam, so
///     bulk ingestion and runtime retrieval can each choose their own model without this boundary changing.
///     <para>
///         The store is a <b>locator</b>. It never stores or returns page bodies; a page is fetched from
///         <see cref="DomainKnowledgePage.PageUrl" /> on demand, after retrieval has selected it.
///     </para>
/// </remarks>
public interface IDomainKnowledgeStore
{



    /// <summary>
    ///     Gets the number of pages currently indexed.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The total row count.</returns>
    Task<int> CountAsync(CancellationToken cancellationToken = default);








    /// <summary>
    ///     Deletes a page by its retrieval URL.
    /// </summary>
    /// <param name="pageUrl">The absolute page URL.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true" /> when a row was deleted; otherwise <see langword="false" />.</returns>
    Task<bool> DeleteByUrlAsync(string pageUrl, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Retrieves a page by its retrieval URL.
    /// </summary>
    /// <param name="pageUrl">The absolute page URL.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The stored page, or <see langword="null" /> when no row carries that URL.</returns>
    Task<DomainKnowledgePage?> GetByUrlAsync(string pageUrl, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Ranks stored pages by cosine similarity to a query embedding.
    /// </summary>
    /// <param name="embedding">The query embedding vector.</param>
    /// <param name="maxResults">The maximum number of results to return.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Matching pages ordered by relevance descending, then by URL for a stable order.</returns>
    /// <remarks>
    ///     Each page is scored against all three of its vectors and takes its <b>maximum</b> score, so a page
    ///     with excellent headings but a weak summary is not penalised. Only pages with a positive score are
    ///     returned.
    /// </remarks>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="embedding" /> is not <see cref="DomainKnowledgeVector.Dimensions" />
    ///     components long.
    /// </exception>
    Task<IReadOnlyList<DomainKnowledgeMatch>> SearchAsync(float[] embedding, int maxResults = 5, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Inserts or updates a page by its retrieval URL, so re-ingesting the same page is idempotent.
    /// </summary>
    /// <param name="page">The page to write. <see cref="DomainKnowledgePage.DocumentId" /> is ignored on insert.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    ///     The stored page with its assigned <see cref="DomainKnowledgePage.DocumentId" />.
    /// </returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when any supplied embedding is present but not <see cref="DomainKnowledgeVector.Dimensions" />
    ///     components long.
    /// </exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page" /> is <see langword="null" />.</exception>
    Task<DomainKnowledgePage> UpsertAsync(DomainKnowledgePage page, CancellationToken cancellationToken = default);
}
