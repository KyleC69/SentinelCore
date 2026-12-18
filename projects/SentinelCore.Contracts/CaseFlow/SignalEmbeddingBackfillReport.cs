// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SignalEmbeddingBackfillReport.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     Records what one signal embedding backfill run did to the persisted signals that lacked a vector.
/// </summary>
/// <remarks>
///     The counts are honest outcome accounting, not a success rate: a skipped signal is one the run
///     correctly left untouched, and the run never fails because a signal could not be embedded.
/// </remarks>
public sealed class SignalEmbeddingBackfillReport
{

    /// <summary>
    ///     How many signals the run processed. Each of them had no embedding when the run found it.
    /// </summary>
    public int Scanned { get; init; }

    /// <summary>
    ///     How many signals were embedded and had their vector persisted to the record.
    /// </summary>
    public int Generated { get; init; }

    /// <summary>
    ///     How many signals the run skipped: either no vector could be produced for the signal's text, or
    ///     the record gained an embedding from another writer while the run was under way.
    /// </summary>
    public int Skipped { get; init; }

    /// <summary>
    ///     The identifier of the model that produced the persisted vectors, so an operator can judge which
    ///     runs are comparable with each other and with the whitelist embeddings.
    /// </summary>
    public string EmbeddingModelId { get; init; } = string.Empty;
}
