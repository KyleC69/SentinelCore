// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         WhitelistMatch.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///   Returns a match result with some details on the pattern and the whitelist entry that matched it.
/// </summary>
/// <remarks>
///     A match is a decision, not a transformation: the inbound signal is unchanged by it. Callers use the
///     match to write an audit record and to stop the signal before it can open a <c>Case</c>.
/// </remarks>
public sealed class WhitelistMatch
{

    /// <summary>
    ///     The database record identifier of the matched Signal entry.
    ///     <see cref="Signal.Id" />
    /// </summary>
    public int SignalId { get; init; }

    /// <summary>
    ///     The database record identifier of the matched whitelist entry. If whitelisted.
    ///     The <see cref="WhitelistEntryItem.Id" /> of the matched entry.
    /// </summary>
    public int SignalWhitelistId { get; init; }

    /// <summary>
    ///     The similarity score of the match.
    /// </summary>
    public double Score { get; init; }





public string Source { get; init; }

}
