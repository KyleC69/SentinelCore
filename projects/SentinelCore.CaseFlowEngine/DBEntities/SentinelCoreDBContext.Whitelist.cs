// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         SentinelCoreDBContext.Whitelist.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

using SentinelCore.CaseFlowEngine.DBEntities;



namespace SentinelCore.CaseFlowEngine.DBEntities;





/// <summary>
///     Whitelist configuration for <see cref="SentinelCoreDBContext" />, applied through the generated
///     partial-model hook so regenerating the context cannot erase it.
/// </summary>
/// <remarks>
///     The whitelist is NOT an optional, additive component: it adds two tables, one sequence, and two columns on
///     <see cref="SignalEntity" />. Nothing here alters an existing table shape or relationship.
/// </remarks>
public partial class SentinelCoreDBContext
{

    /// <summary>
    ///     The operator's signal whitelist entries.
    /// </summary>
    public virtual DbSet<SignalWhitelistEntity> SignalWhitelistEntities { get; set; } = null!;





    /// <summary>
    ///     The audit trail of signals suppressed by the whitelist.
    /// </summary>
    public virtual DbSet<SignalWhitelistHitEntity> SignalWhitelistHitEntities { get; set; } = null!;





    /// <summary>
    ///     Applies the whitelist model configuration to the context.
    /// </summary>
    /// <param name="modelBuilder">The model builder supplied by the generated context.</param>
    private void ConfigureWhitelistModel(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<SignalWhitelistEntity>(entity =>
        {
            entity.Property(e => e.SignalWhitelistId)
                    .HasDefaultValueSql("NEXT VALUE FOR SignalWhitelist_seq")
                    .ValueGeneratedOnAdd();

            entity.Property(e => e.SignalTextHash)
                    .HasMaxLength(64)
                    .IsRequired(false);

            entity.Property(e => e.SignalEmbedding)
                    .HasColumnType("vector(1024)")
                    .HasMaxLength(1024);

            entity.Property(e => e.AddedAt)
                    .HasDefaultValueSql("(getdate())");

            entity.Property(e => e.Notes)
                    .HasMaxLength(4000);

            entity.Property(e => e.SignalText)
                    .IsRequired();
        });

        modelBuilder.Entity<SignalWhitelistHitEntity>(entity =>
        {
            entity.Property(e => e.DetectedAt)
                    .HasDefaultValueSql("(getdate())");

            entity.Property(e => e.SignalText)
                    .IsRequired();
        });

        // The whitelist flag and fingerprint are hand-added to the generated SignalEntity.
        modelBuilder.Entity<SignalEntity>(entity =>
        {
            entity.Property(e => e.IsWhitelisted)
                    .HasDefaultValue(false);

            entity.Property(e => e.SignalTextHash)
                    .HasMaxLength(64);
        });

        modelBuilder.HasSequence<int>("SignalWhitelist_seq").HasMin(1L);
    }

}
