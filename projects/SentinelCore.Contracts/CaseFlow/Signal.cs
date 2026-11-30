// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         Signal.cs
// Author: Kyle L. Crowder
// Build Num:  112518



namespace SentinelCore.Contracts.CaseFlow;





public sealed class Signal
{

    public Signal()
    {
        Notes = string.Empty;
        OrigPrompt = string.Empty;
        SignalText = string.Empty;
        Source = string.Empty;
    }








    public Signal(string signalText, string source)
    {
        SignalText = signalText;
        Source = source;
        Timestamp = DateTime.UtcNow;
        // Initialize non-nullable Notes to an empty string to satisfy CS8618.
        Notes = string.Empty;
        OrigPrompt = string.Empty;
    }








    public int Id { get; set; }

    /// <summary>
    ///     Whether this signal is on the operator's signal whitelist. A whitelisted signal is logged and audited
    ///     but never opens a <c>Case</c>.
    /// </summary>
    public bool IsWhitelisted { get; set; }

    public string Notes { get; set; }
    public string OrigPrompt { get; set; }
    public int SignalId { get; set; }

    /// <summary>
    ///     The signal text exactly as received from its source. This value is never normalized, summarized,
    ///     or rewritten by a model — it is the source of truth for matching and audit.
    /// </summary>
    public string SignalText { get; set; }

    public string Source { get; set; }

    public DateTime Timestamp { get; set; }
}
