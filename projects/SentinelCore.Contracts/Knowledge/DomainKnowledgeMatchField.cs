// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         DomainKnowledgeMatchField.cs
// Author: Kyle L. Crowder
// Build Num:  120221



namespace SentinelCore.Contracts.Knowledge;





/// <summary>
///     Identifies which of a page's three embeddings produced a retrieval match.
/// </summary>
/// <remarks>
///     Surfaced on <see cref="DomainKnowledgeMatch" /> so a caller can tell a heading hit — an operator asking
///     "where does this setting live" — apart from a conceptual summary hit. The distinction is diagnostic
///     now and becomes load-bearing if per-field thresholds are introduced later.
/// </remarks>
public enum DomainKnowledgeMatchField
{

    /// <summary>
    ///     The page was ranked by none of its vectors, or by a vector that scored nothing.
    /// </summary>
    None = 0,



    /// <summary>
    ///     The page matched on its heading text.
    /// </summary>
    Headings = 1,



    /// <summary>
    ///     The page matched on its extracted keywords.
    /// </summary>
    Keywords = 2,



    /// <summary>
    ///     The page matched on its generated summary.
    /// </summary>
    Summary = 3
}