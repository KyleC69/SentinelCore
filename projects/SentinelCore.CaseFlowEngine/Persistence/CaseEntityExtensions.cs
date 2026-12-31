// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         CaseEntityExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.CaseFlowEngine.DBEntities.Data.Entities;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     Maps between the <see cref="Case" /> contract and its <see cref="CaseEntity" /> persistence object.
/// </summary>
/// <remarks>
///     This is the persistence boundary in both directions: callers outside this project never see an EF entity,
///     and an entity never adopts a navigation it was not given by a mapping.
/// </remarks>
public static class CaseEntityExtensions
{
    /// <summary>
    ///     Maps an EF <see cref="CaseEntity" /> to its contract representation.
    /// </summary>
    /// <param name="entity">The persistence entity to map from.</param>
    /// <returns>A new <see cref="Case" /> populated from <paramref name="entity" />.</returns>
    public static Case ToContract(this CaseEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new()
        {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                OpenedAt = entity.CreatedAt,
                CaseTranscript = entity.CaseTranscript ?? string.Empty,
                Status = (CaseStatus)entity.CaseStatus,
                Signal = entity.Signal is null ? new Signal() : entity.Signal.ToContract()
        };
    }





    /// <summary>
    ///     Maps a <see cref="Case" /> contract object to a new <see cref="CaseEntity" />.
    /// </summary>
    /// <param name="dto">The contract object to map from.</param>
    /// <returns>A new <see cref="CaseEntity" /> populated from <paramref name="dto" />.</returns>
    /// <remarks>
    ///     The child collections the entity constructor seeds stay empty: evidence and remediation are appended
    ///     through the Case File, never carried in on the case itself.
    /// </remarks>
    public static CaseEntity ToEntity(this Case dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        return new()
        {
                Id = dto.Id,
                CaseStatus = (int)dto.Status,
                UpdatedAt = DateTime.Now,
                CaseTranscript = dto.CaseTranscript,
                // The case is created with the signal that started it.
                Signal = dto.Signal is null ? null! : dto.Signal.ToEntity()
        };
    }
}
