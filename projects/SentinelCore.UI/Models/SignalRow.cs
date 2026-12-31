// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         SignalRow.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.UI.Models;





/// <summary>
///     A row of the Signal table as the whitelist page shows it: the few fields that tell the
///     operator where the signal came from, when it was first seen, and how many times it has
///     itself been seen.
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
    ///     The identifier of the persisted Signal record.
    /// </summary>
    public int Id { get; init; }

    /// <summary>
    ///     When the signal was first seen.
    /// </summary>
    public DateTime FirstSeen { get; init; }

    /// <summary>
    ///     The signal text exactly as received from its source.
    /// </summary>
    public string SignalText { get; init; } = string.Empty;

    /// <summary>
    ///     The registered origin the signal was received from.
    /// </summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>
    ///     The Signal record's own hit count: how many times this signal has been seen. This is the
    ///     Signal table's statistic — the whitelist entry's suppression count is a different number
    ///     and is never joined onto this row.
    /// </summary>
    public int HitCount { get; init; }














    /// <summary>
    ///     Projects a previously recorded signal into a grid row.
    /// </summary>
    /// <param name="signal">The recorded signal to project.</param>
    /// <returns>A grid row for the signal.</returns>
    public static SignalRow FromSignal(Signal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);

        return new()
        {
                Id = signal.Id,
                SignalText = signal.SignalText,
                Source = signal.Source,
                // The contract calls the table's FirstSeen field "Timestamp".
                FirstSeen = signal.FirstSeen,
                HitCount = signal.HitCount
        };
    }
}
