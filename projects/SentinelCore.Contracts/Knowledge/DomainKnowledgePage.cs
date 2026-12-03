// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         DomainKnowledgePage.cs
// Author: Kyle L. Crowder
// Build Num:  120221



namespace SentinelCore.Contracts.Knowledge;





/// <summary>
///     A pointer to a single page of the domain knowledge corpus, with the vectors used to find it.
///     <para>
///         This type is a <b>locator</b>, not a document. The page body is never persisted here: it is
///         fetched from <see cref="PageUrl" /> on demand, once retrieval has decided the page is relevant.
///         What the row keeps is everything needed to identify, rank and re-fetch the page.
///     </para>
/// </summary>
/// <remarks>
///     The three embeddings describe different views of the same page so a single query embedding can be
///     matched against whichever view suits the question: <see cref="HeadingEmbedding" /> for "where does
///     this setting live", <see cref="KeywordEmbedding" /> for term-heavy lookups, and
///     <see cref="SummaryEmbedding" /> for conceptual questions. The raw text behind each vector is kept
///     beside it for operator audit and debugging; it is derived content, not the page body.
///     <para>
///         Every vector must be <see cref="DomainKnowledgeVector.Dimensions" /> long. A vector of any other
///         length is rejected at the store boundary rather than stored or silently scored as zero.
///     </para>
/// </remarks>
public sealed class DomainKnowledgePage
{



    /// <summary>
    ///     Gets the moment the source page was last updated, as reported by the publisher.
    /// </summary>
    /// <remarks>
    ///     This is the publisher's timestamp, not the moment this row was written. It drives incremental
    ///     refresh: an unchanged value means the page does not need re-fetching.
    /// </remarks>
    public DateTime? DocLastUpdated { get; init; }

    /// <summary>
    ///     Gets the database record identifier of the page.
    /// </summary>
    public int DocumentId { get; init; }



    /// <summary>
    ///     Gets the generated summary of the page, or <see langword="null" /> when none was produced.
    /// </summary>
    public string? GeneratedSummary { get; init; }



    /// <summary>
    ///     Gets the heading embedding vector, or <see langword="null" /> when the headings were not embedded.
    /// </summary>
    public float[]? HeadingEmbedding { get; init; }



    /// <summary>
    ///     Gets the concatenated heading text of the page, or <see langword="null" /> when it has none.
    /// </summary>
    public string? Headings { get; init; }



    /// <summary>
    ///     Gets the keyword embedding vector, or <see langword="null" /> when the keywords were not embedded.
    /// </summary>
    public float[]? KeywordEmbedding { get; init; }



    /// <summary>
    ///     Gets the extracted keywords of the page, or <see langword="null" /> when none were produced.
    /// </summary>
    public string? Keywords { get; init; }



    /// <summary>
    ///     Gets the absolute URL the page body is fetched from when retrieval selects it.
    /// </summary>
    public string? PageUrl { get; init; }



    /// <summary>
    ///     Gets the identifier of the knowledge source the page was ingested from.
    /// </summary>
    public int SourceId { get; init; }



    /// <summary>
    ///     Gets the summary embedding vector, or <see langword="null" /> when the summary was not embedded.
    /// </summary>
    public float[]? SummaryEmbedding { get; init; }
}