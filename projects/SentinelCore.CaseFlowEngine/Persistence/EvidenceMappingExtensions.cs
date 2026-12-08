// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         EvidenceMappingExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     Provides extension methods that map between <see cref="Evidence" /> contract
///     objects and <see cref="EvidenceEntity" /> persistence objects.
/// </summary>
public static class EvidenceMappingExtensions
{



    /// <summary>
    ///     Maps the DTO instance to the corresponding EF Entity.
    /// </summary>
    /// <returns>The mapped EF Entity.</returns>
    public static EvidenceEntity ToEntity(this Evidence evidence)
    {
        // Implementation logic will go here, mapping all public properties
        // to the fields of the EvidenceToEntity structure.
        return new()
        {

                // Example mapping:
                Id = evidence.Id,
                CollectorAgent = evidence.CollectorAgent,
                SourcePath = evidence.SourcePath,
                SourceType = evidence.SourceType,
                Observation = evidence.Observation,
                ObservedAt = evidence.ObservedAt,
                CreatedAt = evidence.CreatedAt,
                Confidence = evidence.Confidence,
                CaseId = evidence.CaseId,
                // A detached evidence DTO carries no parent case: mapping it must not throw and
                // must not materialise a phantom CaseEntity graph. The gateway assigns the
                // authoritative CaseId from its own parameter, never from the navigation.
                CaseEntity = evidence.Case is null ? null : evidence.Case.ToEntity()
                // Other properties...
        };
    }
}
