// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SignalWhitelistEntry.cs
// Author: Kyle L. Crowder
// Build Num:  112518



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     A single operator-curated entry on the <see cref="Signal" /> whitelist.
///     Whitelisted signals are logged and audited but never open a <c>Case</c>.
/// </summary>
/// <remarks>
///     The entry keeps the signal text verbatim as it was received from its source, together with the
///     embedding of that text and the identifier of the embedding model that produced it. Vectors from
///     different models are not comparable, so the model identifier must be stored alongside the vector
///     and honoured when matching.
/// </remarks>
public sealed class SignalWhitelistEntry
{

    /// <summary>
    ///     The database record identifier of the whitelist entry.
    /// </summary>
    public int Id { get; init; }

    /// <summary>
    ///     The operator-facing sequence number of the whitelist entry.
    /// </summary>
    public int SignalWhitelistId { get; init; }

    /// <summary>
    ///     The signal text exactly as received from its source, with no normalization or summarization.
    /// </summary>
    public string SignalText { get; init; } = string.Empty;

    /// <summary>
    ///     The registered origin of the whitelisted signal.
    /// </summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>
    ///     The operator-supplied reason the signal is considered benign.
    /// </summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>
    ///     The identifier of the embedding model that produced the stored vector, or an empty string when no
    ///     vector was stored.
    /// </summary>
    public string EmbeddingModelId { get; init; } = string.Empty;

    /// <summary>
    ///     The moment the entry was added by the operator.
    /// </summary>
    public DateTime AddedAt { get; init; }

    /// <summary>
    ///     The identity of the operator that added the entry.
    /// </summary>
    public string AddedBy { get; init; } = string.Empty;

    /// <summary>
    ///     The number of times the whitelist has suppressed a matching signal.
    /// </summary>
    public int HitCount { get; init; }

    /// <summary>
    ///     The moment the whitelist last suppressed a matching signal, or <c>null</c> when never hit.
    /// </summary>
    public DateTime? LastHitAt { get; init; }

}
