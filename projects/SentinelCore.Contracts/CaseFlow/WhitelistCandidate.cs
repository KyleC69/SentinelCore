// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         WhitelistCandidate.cs
// Author: Kyle L. Crowder
// Build Num:  112518



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     A signal that has already been recorded by the platform, presented to the operator as a candidate
///     for the <see cref="Signal" /> whitelist.
/// </summary>
/// <remarks>
///     Candidates come from previously entered signals. The operator selects from what the platform has
///     actually observed rather than retyping text, so a whitelist entry always refers to a real signal.
/// </remarks>
public sealed class WhitelistCandidate
{

    /// <summary>
    ///     The database record identifier of the persisted signal.
    /// </summary>
    public int SignalEntityId { get; init; }

    /// <summary>
    ///     The operator-facing sequence number of the persisted signal.
    /// </summary>
    public int SignalId { get; init; }

    /// <summary>
    ///     The signal text exactly as received from its source.
    /// </summary>
    public string SignalText { get; init; } = string.Empty;

    /// <summary>
    ///     The registered origin of the signal.
    /// </summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>
    ///     When the signal was first seen by the platform.
    /// </summary>
    public DateTime FirstSeen { get; init; }

    /// <summary>
    ///     Whether the signal is already on the whitelist.
    /// </summary>
    public bool IsWhitelisted { get; init; }

    /// <summary>
    ///     The <see cref="SignalWhitelistEntry.SignalWhitelistId" /> of the matching whitelist entry, or
    ///     <c>null</c> when the signal is not whitelisted.
    /// </summary>
    public int? SignalWhitelistId { get; init; }

}
