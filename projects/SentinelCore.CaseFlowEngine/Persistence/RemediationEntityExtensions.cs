// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         RemediationEntityExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Persistence;





public static class RemediationEntityExtensions
{
    /// <summary>
    ///     Maps a DTO to its EF Entity representation.
    ///     This must be used by the CaseFlowEngine service layer.
    /// </summary>
    public static RemediationEntity ToEntity(this Remediation dto)
    {
        return new()
        {
                Id = dto.Id,
                CaseId = dto.CaseID,
                AgentVerified = false,
                Summary = dto.Summary,
                Command = dto.Command,
                Confidence = dto.Confidence,
                Impact = dto.Impact,
                CaseEntity = null,
                Notes = dto.Notes
        };
    }
}