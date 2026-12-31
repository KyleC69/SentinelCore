// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         EvidenceMappingExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.CaseFlowEngine.DBEntities.Data.Entities;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     Maps the <see cref="Evidence" /> contract onto its <see cref="EvidenceEntity" /> persistence object.
/// </summary>
public static class EvidenceMappingExtensions
{
    /// <summary>
    ///     Maps the contract object to a new EF entity.
    /// </summary>
    /// <param name="evidence">The evidence to map from.</param>
    /// <returns>A new <see cref="EvidenceEntity" /> populated from <paramref name="evidence" />.</returns>
    /// <remarks>
    ///     The evidence number belongs to the report that cites the observation, so it is carried through as given
    ///     and stored as the report's own identifier for it. The record identifier and the report record are the
    ///     database's and the Case File's to assign, never the contract's. The parent navigations are never adopted
    ///     from the contract: the report is scoped by the module, and a mapped navigation would graft a phantom
    ///     report into the change graph.
    /// </remarks>
    public static EvidenceEntity ToEntity(this Evidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);

        return new()
        {
                ReportEvidenceId = evidence.ReportEvidenceId,
                Source = evidence.Source,
                Observation = evidence.Observation,
                Reliability = evidence.Reliability,
                Classification = evidence.Classification,
                Relevance = evidence.Relevance,
                Impact = evidence.Impact,
                CollectionDate = evidence.CollectionDate,
                Case = null!,
                CaseReport = null!
        };
    }





    /// <summary>
    ///     Maps a stored entity back to its contract representation.
    /// </summary>
    /// <param name="entity">The persistence entity to map from.</param>
    /// <returns>A new <see cref="Evidence" /> populated from <paramref name="entity" />.</returns>
    public static Evidence ToContract(this EvidenceEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new()
        {
                Id = entity.Id,
                // The stored column is fixed width, so its trailing padding is storage, not part of the label.
                ReportEvidenceId = entity.ReportEvidenceId?.TrimEnd() ?? string.Empty,
                Source = entity.Source ?? string.Empty,
                Observation = entity.Observation ?? string.Empty,
                Reliability = entity.Reliability ?? string.Empty,
                Classification = entity.Classification ?? string.Empty,
                Relevance = entity.Relevance ?? string.Empty,
                Impact = entity.Impact ?? string.Empty,
                CollectionDate = entity.CollectionDate
        };
    }
}
