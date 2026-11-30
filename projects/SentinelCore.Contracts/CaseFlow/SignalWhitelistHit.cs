// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SignalWhitelistHit.cs
// Author: Kyle L. Crowder
// Build Num:  112518



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     The audit record written when a signal was suppressed by the whitelist: the signal was received,
///     matched a whitelist entry, and was therefore logged but never investigated.
/// </summary>
/// <remarks>
///     A hit is evidence of a suppression decision and never a <c>Case</c>. It exists so an operator can
///     see, after the fact, exactly which signals the whitelist silenced and how confident the match was.
/// </remarks>
public sealed class SignalWhitelistHit
{

    /// <summary>
    ///     The database record identifier of the hit.
    /// </summary>
    public int Id { get; init; }

    /// <summary>
    ///     The <see cref="SignalWhitelistEntry.SignalWhitelistId" /> of the entry that produced the suppression.
    /// </summary>
    public int SignalWhitelistId { get; init; }

    /// <summary>
    ///     The signal text exactly as received from its source at the moment it was suppressed.
    /// </summary>
    public string SignalText { get; init; } = string.Empty;

    /// <summary>
    ///     The registered origin of the suppressed signal.
    /// </summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>
    ///     The similarity score of the match, or <c>1.0</c> when the match was an exact text match.
    /// </summary>
    public double MatchScore { get; init; }

    /// <summary>
    ///     How the suppression was matched (exact text or embedding similarity).
    /// </summary>
    public WhitelistMatchKind MatchKind { get; init; }

    /// <summary>
    ///     The identifier of the embedding model used for the comparison, or an empty string for an exact match.
    /// </summary>
    public string EmbeddingModelId { get; init; } = string.Empty;

    /// <summary>
    ///     The moment the suppression occurred.
    /// </summary>
    public DateTime DetectedAt { get; init; }

}
