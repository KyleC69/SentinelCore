// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ISignalEmbeddingBackfillService.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Contracts.CaseFlow;





namespace SentinelCore.Orchestrations.Abstractions;





/// <summary>
///     Fills the <c>Embedding</c> column of persisted signals that do not have a vector yet, so every signal
///     becomes comparable by meaning no matter when it was recorded or whether the embedder was reachable
///     at recording time.
/// </summary>
/// <remarks>
///     The run is bounded and stays idempotent: it only processes records whose Embedding column is absent,
///     and a record that gained a vector while the run was under way is left alone. A signal whose text
///     cannot produce a vector is skipped and counted, never blocked — the same fail-open contract the
///     workflow gate and the whitelist admin surface already honour.
/// </remarks>
public interface ISignalEmbeddingBackfillService
{

    /// <summary>
    ///     Generates embeddings for the next batch of signals that do not have one and persists them to the
    ///     signal records.
    /// </summary>
    /// <param name="maxResults">The maximum number of missing embeddings the run may process.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A report of what the run scanned, generated, and skipped, and of the model that produced the vectors.</returns>
    Task<SignalEmbeddingBackfillReport> BackfillSignalEmbeddingsAsync(int maxResults = 250, CancellationToken cancellationToken = default);
}
