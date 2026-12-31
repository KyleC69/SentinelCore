// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         RemediationMappingExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.CaseFlowEngine.DBEntities.Data.Entities;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     Maps the <see cref="Remediation" /> contract onto its <see cref="RemediationEntity" /> persistence object.
/// </summary>
public static class RemediationMappingExtensions
{
    /// <summary>
    ///     Maps the contract object to a new EF entity.
    /// </summary>
    /// <param name="remediation">The recommendation to map from.</param>
    /// <returns>A new <see cref="RemediationEntity" /> populated from <paramref name="remediation" />.</returns>
    /// <remarks>
    ///     The verification column is deliberately not mapped: whether a remediation was verified belongs to the
    ///     verification workflow, not to the record that carries the recommendation.
    /// </remarks>
    public static RemediationEntity ToEntity(this Remediation remediation)
    {
        ArgumentNullException.ThrowIfNull(remediation);

        return new()
        {
                Summary = remediation.Summary,
                Command = remediation.Command,
                Confidence = remediation.Confidence,
                Impact = remediation.Impact,
                Notes = remediation.Notes,
                CaseReport = null!
        };
    }
}
