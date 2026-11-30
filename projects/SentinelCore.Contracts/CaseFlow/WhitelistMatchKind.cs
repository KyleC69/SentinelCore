// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         WhitelistMatchKind.cs
// Author: Kyle L. Crowder
// Build Num:  112518



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     How an inbound signal was determined to be on the operator's whitelist.
/// </summary>
public enum WhitelistMatchKind
{

    /// <summary>
    ///     The signal matched no whitelist entry.
    /// </summary>
    None = 0,

    /// <summary>
    ///     The signal text matched a whitelist entry verbatim (after case and whitespace folding).
    /// </summary>
    ExactText = 1,

    /// <summary>
    ///     The signal embedding was at or above the configured similarity threshold for a whitelist entry.
    /// </summary>
    Embedding = 2

}
