// Solution: SentinelCore
// Project:   SentinelCore.RemoteKb
// File:         DomainKnowledgePageEntity.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.Data.SqlTypes;




namespace SentinelCore.RemoteKb.DBEntities.Data.Entities;





/// <summary>
///     A single row of <c>dbo.DomainKnowledgePage</c>: a pointer to one page of the remote knowledge corpus,
///     with the vectors used to find it.
/// </summary>
/// <remarks>
///     Hand-authored rather than Power Tools generated, so the fluent configuration in
///     <c>DomainKnowledgePageEntityConfiguration</c> is the single authority for column shape and cannot be
///     silently rewritten by a regeneration. The page body is intentionally absent: this table locates pages,
///     it does not store them.
///     <para>
///         Every vector column is <c>vector(1024, float32)</c>. The width comes from
///         <c>DomainKnowledgeVector.Dimensions</c> so the constant exists once in the platform.
///     </para>
/// </remarks>
[Table("DomainKnowledgePage", Schema = "dbo")]
public class DomainKnowledgePageEntity
{



    /// <summary>
    ///     Gets or sets the moment the source page was last updated, as reported by the publisher.
    /// </summary>
    public DateTime? DocLastUpdated { get; set; }

    /// <summary>
    ///     Gets or sets the surrogate key.
    /// </summary>
    public int DocumentId { get; set; }



    /// <summary>
    ///     Gets or sets the generated summary of the page.
    /// </summary>
    public string? GeneratedSummary { get; set; }



    /// <summary>
    ///     Gets or sets the embedding of <see cref="Headings" />.
    /// </summary>
    public SqlVector<float>? HeadingEmbedding { get; set; }



    /// <summary>
    ///     Gets or sets the concatenated heading text of the page.
    /// </summary>
    public string? Headings { get; set; }



    /// <summary>
    ///     Gets or sets the embedding of <see cref="Keywords" />.
    /// </summary>
    public SqlVector<float>? KeywordEmbedding { get; set; }



    /// <summary>
    ///     Gets or sets the extracted keywords of the page.
    /// </summary>
    public string? Keywords { get; set; }



    /// <summary>
    ///     Gets or sets the absolute URL the page body is fetched from.
    /// </summary>
    public string? PageUrl { get; set; }



    /// <summary>
    ///     Gets or sets the identifier of the knowledge source this page was ingested from.
    /// </summary>
    public int SourceId { get; set; }



    /// <summary>
    ///     Gets or sets the embedding of <see cref="GeneratedSummary" />.
    /// </summary>
    public SqlVector<float>? SummaryEmbedding { get; set; }
}