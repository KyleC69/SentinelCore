// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         SignalRow.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.UI.Models;





/// <summary>
///     Represents one signal in the whitelist page: either a previously recorded signal the operator may
///     whitelist, or an existing whitelist entry.
/// </summary>
public sealed class SignalRow
{
    /// <summary>
    ///     The first line of the signal text, used as the grid's display text.
    /// </summary>
    public string DisplayText
    {
        get => string.IsNullOrWhiteSpace(SignalText) ? "(empty signal)" : SignalText.ReplaceLineEndings(" ").Trim();
    }

    /// <summary>
    ///     When the signal was first seen or the entry was added.
    /// </summary>
    public DateTime FirstSeen { get; init; }

    /// <summary>
    ///     The number of times the whitelist suppressed this signal.
    /// </summary>
    public int HitCount { get; init; }

    /// <summary>
    ///     Whether the signal is currently on the whitelist.
    /// </summary>
    public bool IsWhitelisted { get; set; }

    /// <summary>
    ///     The operator-supplied reason the signal is benign.
    /// </summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>
    ///     The database record identifier of the persisted signal, or zero for a whitelist-only row.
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
    ///     The <see cref="SignalWhitelistEntry.SignalWhitelistId" /> of the matching whitelist entry, or
    ///     <c>null</c> when the signal is not whitelisted.
    /// </summary>
    public int? SignalWhitelistId { get; init; }

    /// <summary>
    ///     The registered origin of the signal.
    /// </summary>
    public string Source { get; init; } = string.Empty;








    /// <summary>
    ///     Projects a whitelist candidate into a grid row.
    /// </summary>
    /// <param name="candidate">The candidate to project.</param>
    /// <returns>A grid row for the candidate.</returns>
    public static SignalRow FromCandidate(WhitelistCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        return new()
        {
                SignalEntityId = candidate.SignalEntityId,
                SignalId = candidate.SignalId,
                SignalText = candidate.SignalText,
                Source = candidate.Source,
                FirstSeen = candidate.FirstSeen,
                IsWhitelisted = candidate.IsWhitelisted,
                SignalWhitelistId = candidate.SignalWhitelistId
        };
    }








    /// <summary>
    ///     Projects a whitelist entry into a grid row.
    /// </summary>
    /// <param name="entry">The entry to project.</param>
    /// <returns>A grid row for the entry.</returns>
    public static SignalRow FromEntry(SignalWhitelistEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return new()
        {
                SignalText = entry.SignalText,
                Source = entry.Source,
                Notes = entry.Notes,
                FirstSeen = entry.AddedAt,
                IsWhitelisted = true,
                HitCount = entry.HitCount,
                SignalWhitelistId = entry.SignalWhitelistId
        };
    }
}