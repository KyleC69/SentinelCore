// Solution: SentinelCore
// Project:   SentinelCore.RemoteKb
// File:         SentinelRAGDBContext.DomainKnowledge.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.EntityFrameworkCore;

using SentinelCore.RemoteKb.DBEntities.Data.Config;
using SentinelCore.RemoteKb.DBEntities.Data.Entities;




namespace SentinelCore.RemoteKb.Persistence;





/// <summary>
///     Hand-authored half of <see cref="SentinelRAGDBContext" />, holding the domain knowledge model.
/// </summary>
/// <remarks>
///     Kept in its own partial, separate from the Power Tools generated files, for the same reason the Case
///     Flow Engine keeps <c>SentinelCoreDBContext.Whitelist.cs</c> apart: regenerating the scaffold must not
///     drop the mapping. <c>OnModelCreating</c> in the generated partial already calls
///     <c>OnModelCreatingPartial</c>, so this type only has to hook the configuration into that partial method.
/// </remarks>
public partial class SentinelRAGDBContext
{

    /// <summary>
    ///     Gets or sets the set of domain knowledge pages.
    /// </summary>
    public DbSet<DomainKnowledgePageEntity> DomainKnowledgePages { get; set; } = null!;








    /// <summary>
    ///     Applies the hand-authored configuration for this context.
    /// </summary>
    /// <param name="modelBuilder">The model builder supplied by the generated partial.</param>
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new DomainKnowledgePageEntityConfiguration());
    }
}