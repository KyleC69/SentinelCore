// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         DomainKnowledgeOptions.cs
// Author: Kyle L. Crowder
// Build Num:  120221



namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     Configuration for the domain knowledge index and its retrieval behaviour.
/// </summary>
/// <remarks>
///     Deliberately separate from <see cref="RagSearchOptions" />: that type describes an in-memory keyword
///     index that no longer reflects how knowledge is retrieved, and conflating the two would carry its dead
///     settings — <c>VectorSearchEnabled</c>, <c>AutoInjectEnabled</c> — into a component that has no use for
///     them.
/// </remarks>
public sealed class DomainKnowledgeOptions
{



    /// <summary>
    ///     Gets or sets the embedding endpoint.
    /// </summary>
    public string EmbeddingEndpoint { get; set; } = "http://127.0.0.1:11434";



    /// <summary>
    ///     Gets or sets the identifier of the embedding model that produces both stored and query vectors.
    /// </summary>
    /// <remarks>
    ///     Recorded for diagnostics and for detecting an embedding-model change, which invalidates every
    ///     stored vector. The output width is not configured here — it is fixed by
    ///     <c>DomainKnowledgeVector.Dimensions</c>, because SQL Server cannot express a configurable vector
    ///     dimension per database anyway.
    /// </remarks>
    public string EmbeddingModelId { get; set; } = "mxbai-embed-large";

    /// <summary>
    ///     Gets or sets a value indicating whether domain knowledge retrieval is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;



    /// <summary>
    ///     Gets or sets the number of keywords generated per page.
    /// </summary>
    public int KeywordsPerPage { get; set; } = 25;



    /// <summary>
    ///     Gets or sets the number of pages a retrieval query returns by default.
    /// </summary>
    public int MaxResults { get; set; } = 5;



    /// <summary>
    ///     Gets or sets the maximum number of characters of a page sent to the summary model.
    /// </summary>
    /// <remarks>
    ///     A long page is truncated to this length before summarisation. This is <b>not</b> chunking: nothing
    ///     is split, stored or embedded per chunk, and the discarded remainder is never persisted.
    /// </remarks>
    public int MaxSummaryInputCharacters { get; set; } = 12_000;



    /// <summary>
    ///     Gets or sets the minimum cosine similarity a page must score to be returned.
    /// </summary>
    /// <remarks>
    ///     Left permissive by default: the fused maximum across three vectors is not directly comparable to a
    ///     single-vector threshold, and a value tuned for one embedding model is meaningless for another. The
    ///     threshold is intended to be calibrated against a populated index, not guessed before one exists.
    /// </remarks>
    public double RelevanceThreshold { get; set; } = 0.5;



    /// <summary>
    ///     Gets or sets the model that generates page summaries and keywords during ingestion.
    /// </summary>
    public string SummaryModelId { get; set; } = "llama3.1:8b";
}