// Solution: SentinelCore
// Project:   SentinelCore.RemoteKb
// File:         DomainKnowledgePageEntityConfiguration.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SentinelCore.Contracts.Knowledge;
using SentinelCore.RemoteKb.DBEntities.Data.Entities;




namespace SentinelCore.RemoteKb.DBEntities.Data.Config;





/// <summary>
///     Maps <see cref="DomainKnowledgePageEntity" /> to <c>dbo.DomainKnowledgePage</c>.
/// </summary>
/// <remarks>
///     This is the <b>only</b> place the vector dimension is written for this database. Every vector column
///     derives its type from <see cref="DomainKnowledgeVector.Dimensions" />, so the entity, the configuration
///     and the contract constant cannot drift apart. The previous approach — a literal <c>"vector(1024)"</c>
///     repeated across entity attributes, fluent configuration and migration files — is exactly the drift
///     this configuration exists to prevent.
/// </remarks>
public sealed class DomainKnowledgePageEntityConfiguration : IEntityTypeConfiguration<DomainKnowledgePageEntity>
{

    /// <summary>
    ///     The SQL Server column type for every vector column, built from the single dimension constant.
    /// </summary>
    /// <remarks>
    ///     <c>vector(n)</c> rather than <c>vector(n, float32)</c>: the two are identical to SQL Server — float32
    ///     is the default element type — but the shorter spelling is the one EF Core's SQL Server provider
    ///     parses to extract the dimension. Without a dimension the provider refuses to build the model, so the
    ///     longer spelling is a build-time failure rather than a cosmetic preference.
    /// </remarks>
    private static readonly string VectorColumnType = $"vector({DomainKnowledgeVector.Dimensions})";








    /// <summary>
    ///     Maps the knowledge page entity to the <c>dbo.DomainKnowledgePage</c> table: the clustered
    ///     <c>DocumentId</c> key, each property's column name and type, and the three vector columns whose
    ///     width is composed from the contract dimension constant.
    /// </summary>
    /// <param name="builder">The entity type builder EF supplies.</param>
    public void Configure(EntityTypeBuilder<DomainKnowledgePageEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("DomainKnowledgePage", "dbo");

        builder.HasKey(x => x.DocumentId).HasName("PK_WinDocsHub").IsClustered();

        builder.Property(x => x.DocumentId).HasColumnName(@"DocumentId").HasColumnType("int").ValueGeneratedOnAdd().UseIdentityColumn();
        builder.Property(x => x.SourceId).HasColumnName(@"SourceId").HasColumnType("int").IsRequired();
        builder.Property(x => x.GeneratedSummary).HasColumnName(@"GeneratedSummary").HasColumnType("nvarchar(max)").IsRequired(false);
        builder.Property(x => x.SummaryEmbedding).HasColumnName(@"SummaryEmbedding").HasColumnType(VectorColumnType).HasMaxLength(DomainKnowledgeVector.Dimensions).IsRequired(false);
        builder.Property(x => x.Headings).HasColumnName(@"Headings").HasColumnType("nvarchar(max)").IsRequired(false);
        builder.Property(x => x.HeadingEmbedding).HasColumnName(@"HeadingEmbedding").HasColumnType(VectorColumnType).HasMaxLength(DomainKnowledgeVector.Dimensions).IsRequired(false);
        builder.Property(x => x.Keywords).HasColumnName(@"Keywords").HasColumnType("nvarchar(max)").IsRequired(false);
        builder.Property(x => x.KeywordEmbedding).HasColumnName(@"KeywordEmbedding").HasColumnType(VectorColumnType).HasMaxLength(DomainKnowledgeVector.Dimensions).IsRequired(false);
        builder.Property(x => x.DocLastUpdated).HasColumnName(@"DocLastUpdated").HasColumnType("datetime2").IsRequired(false);
        builder.Property(x => x.PageUrl).HasColumnName(@"PageUrl").HasColumnType("nvarchar(450)").IsRequired(false);

        // The unique key is what makes ingestion idempotent: a page is upserted by URL, never duplicated.
        // It also serves every lookup by URL, so no separate non-unique index is needed.
        //
        // HasFilter(null) suppresses the filtered-index convention EF applies to a unique index over a
        // nullable column. The deployed index is unfiltered, and that is the stronger guarantee: at most one
        // NULL URL may exist. The store refuses a page without a URL anyway, so a NULL row is a bug, not a
        // legitimate second entry.
        builder.HasIndex(x => x.PageUrl).HasDatabaseName("UQ_WinDocsHub_PageURL").IsUnique().HasFilter(null);

        // Incremental refresh filters on the publisher's timestamp, so it needs its own index.
        builder.HasIndex(x => x.DocLastUpdated).HasDatabaseName("IX_DomainKnowledgePage_DocLastUpdated");
    }
}
