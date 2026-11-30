// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         WhitelistMatch.cs
// Author: Kyle L. Crowder
// Build Num:  112518



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     Describes why a signal was judged to be on the operator's whitelist.
/// </summary>
/// <remarks>
///     A match is a decision, not a transformation: the inbound signal is unchanged by it. Callers use the
///     match to write an audit record and to stop the signal before it can open a <c>Case</c>.
/// </remarks>
public sealed class WhitelistMatch
{

    /// <summary>
    ///     The database record identifier of the matched whitelist entry.
    /// </summary>
    public int Id { get; init; }

    /// <summary>
    ///     The <see cref="SignalWhitelistEntry.SignalWhitelistId" /> of the matched entry.
    /// </summary>
    public int SignalWhitelistId { get; init; }

    /// <summary>
    ///     The whitelisted signal text that the inbound signal matched.
    /// </summary>
    public string SignalText { get; init; } = string.Empty;

    /// <summary>
    ///     The registered origin recorded on the matched whitelist entry.
    /// </summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>
    ///     The similarity score of the match, or <c>1.0</c> when the match was an exact text match.
    /// </summary>
    public double Score { get; init; }

    /// <summary>
    ///     How the match was determined.
    /// </summary>
    public WhitelistMatchKind MatchKind { get; init; }

}
