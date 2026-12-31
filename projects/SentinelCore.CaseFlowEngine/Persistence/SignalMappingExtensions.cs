// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         SignalMappingExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.CaseFlowEngine.DBEntities.Data.Entities;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     Maps between the <see cref="Signal" /> contract and its <see cref="SignalEntity" /> persistence object.
/// </summary>
public static class SignalMappingExtensions
{
    /// <summary>
    ///     Maps a <see cref="SignalEntity" /> persistence object back to its <see cref="Signal" /> contract
    ///     representation. Persistence types never leave this project.
    /// </summary>
    /// <param name="entity">The persistence entity to map from.</param>
    /// <returns>A new <see cref="Signal" /> populated from <paramref name="entity" />.</returns>
    public static Signal ToContract(this SignalEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new()
        {
                Id = entity.Id,
                SignalText = entity.SignalText ?? string.Empty,
                Source = entity.Source ?? string.Empty,
                Notes = entity.Notes ?? string.Empty,
                // Whitelist membership is owned by the whitelist entry table; a signal carries no flag to copy,
                // so the contract value stays at its default until a store fills it.
                FirstSeen = entity.FirstSeen
        };
    }





    /// <summary>
    ///     Maps a <see cref="Signal" /> contract object to a new <see cref="SignalEntity" />.
    /// </summary>
    /// <param name="signal">The source signal to map from.</param>
    /// <returns>A new <see cref="SignalEntity" /> populated from <paramref name="signal" />.</returns>
    /// <remarks>
    ///     The signal text is copied verbatim. The whitelist derives its fingerprint from that text when it records
    ///     an entry, so nothing derived is stored on the signal itself.
    /// </remarks>
    public static SignalEntity ToEntity(this Signal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);

        return new()
        {
                Id = signal.Id,
                CaseId = 0, // or map if the contract exposes CaseId
                SignalText = signal.SignalText,
                Source = signal.Source,
                FirstSeen = signal.FirstSeen,
                Notes = signal.Notes
        };
    }
}
