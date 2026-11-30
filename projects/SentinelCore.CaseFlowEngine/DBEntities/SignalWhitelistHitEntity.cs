// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         SignalWhitelistHitEntity.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

using SentinelCore.Contracts.CaseFlow;



namespace SentinelCore.CaseFlowEngine.DBEntities;





/// <summary>
///     Persistence record of a signal that was suppressed by the whitelist: received, matched, logged, and
///     deliberately not investigated.
/// </summary>
/// <remarks>
///     The hit is the operator-visible audit trail. It deliberately duplicates the signal text so the record
///     stays meaningful even if the whitelist entry is later removed.
/// </remarks>
[Table("SignalWhitelistHit")]
[Index(nameof(SignalWhitelistId), Name = "IX_SignalWhitelistHit_SignalWhitelistId")]
[Index(nameof(DetectedAt), Name = "IX_SignalWhitelistHit_DetectedAt")]
public sealed class SignalWhitelistHitEntity
{

    /// <summary>
    ///     The database record identifier.
    /// </summary>
    [Key]
    public int Id { get; set; }





    /// <summary>
    ///     The <see cref="SignalWhitelistEntity.SignalWhitelistId" /> of the entry that produced the suppression.
    /// </summary>
    public int SignalWhitelistId { get; set; }





    /// <summary>
    ///     The suppressed signal text, exactly as received from its source.
    /// </summary>
    [Required]
    public string SignalText { get; set; } = string.Empty;





    /// <summary>
    ///     The registered origin of the suppressed signal.
    /// </summary>
    [MaxLength(256)]
    public string Source { get; set; } = string.Empty;





    /// <summary>
    ///     The similarity score of the match, or <c>1.0</c> for an exact text match.
    /// </summary>
    public double MatchScore { get; set; }





    /// <summary>
    ///     How the suppression was matched.
    /// </summary>
    public WhitelistMatchKind MatchKind { get; set; }





    /// <summary>
    ///     The identifier of the embedding model used for the comparison.
    /// </summary>
    [MaxLength(128)]
    public string EmbeddingModelId { get; set; } = string.Empty;





    /// <summary>
    ///     The moment the suppression occurred.
    /// </summary>
    public DateTime DetectedAt { get; set; }

}
