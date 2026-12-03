// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         DomainKnowledgeMatch.cs
// Author: Kyle L. Crowder
// Build Num:  120221



namespace SentinelCore.Contracts.Knowledge;





/// <summary>
///     A page returned by a knowledge retrieval query, with the relevance score that ranked it.
/// </summary>
/// <remarks>
///     Carries enough to act on the result without a second round-trip: the page can be identified, shown to
///     an operator, and — if the caller decides the score is high enough — fetched from
///     <see cref="PageUrl" />. The body is deliberately absent; this type answers "which page", not "what
///     does it say".
/// </remarks>
public sealed class DomainKnowledgeMatch
{



    /// <summary>
    ///     Gets the moment the source page was last updated, as reported by the publisher.
    /// </summary>
    public DateTime? DocLastUpdated { get; init; }

    /// <summary>
    ///     Gets the database record identifier of the matched page.
    /// </summary>
    public int DocumentId { get; init; }



    /// <summary>
    ///     Gets the generated summary of the page, when one exists.
    /// </summary>
    public string? GeneratedSummary { get; init; }



    /// <summary>
    ///     Gets the extracted keywords of the page, when any exist.
    /// </summary>
    public string? Keywords { get; init; }



    /// <summary>
    ///     Gets the view of the page that produced <see cref="RelevanceScore" />.
    /// </summary>
    public DomainKnowledgeMatchField MatchedOn { get; init; }



    /// <summary>
    ///     Gets the absolute URL the page body is fetched from.
    /// </summary>
    public string? PageUrl { get; init; }



    /// <summary>
    ///     Gets the cosine similarity between the query and the best-matching view of this page, in the range
    ///     <c>-1</c> to <c>1</c>.
    /// </summary>
    /// <remarks>
    ///     The score is the maximum across the page's heading, keyword and summary vectors, so it reports how
    ///     well the page matched on <i>any</i> axis rather than an average that would punish a page for having
    ///     a weak summary but excellent headings.
    /// </remarks>
    public double RelevanceScore { get; init; }
}