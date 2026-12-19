// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SignalEmbeddingBackfillService.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Orchestrations.Abstractions;





namespace SentinelCore.Orchestrations.Infrastructure;





/// <summary>
///     Composes the signal repository with the embedding seam to fill the Embedding column of every
///     recorded signal that does not have a vector yet.
/// </summary>
/// <remarks>
///     Embedding happens here, not in the persistence layer, for the same reason the whitelist embeds
///     here: the store never needs an AI dependency. Each signal is embedded once from its verbatim
///     <see cref="Signal.SignalText" /> and the vector is written back to the record. A signal the
///     embedder cannot vector is skipped and counted; the run continues and never fails because of it.
/// </remarks>
public sealed class SignalEmbeddingBackfillService : ISignalEmbeddingBackfillService
{
    private readonly ISignalEmbedder _embedder;
    private readonly ILogger<SignalEmbeddingBackfillService> _logger;
    private readonly ISignalRepository _signals;





    /// <summary>
    ///     Initializes a new instance of the <see cref="SignalEmbeddingBackfillService" /> class.
    /// </summary>
    /// <param name="signalRepository">The persistence seam for the signal records.</param>
    /// <param name="embedder">The embedder that produces the vectors.</param>
    /// <param name="logger">The logger for backfill diagnostics.</param>
    public SignalEmbeddingBackfillService(ISignalRepository signalRepository, ISignalEmbedder embedder, ILogger<SignalEmbeddingBackfillService> logger)
    {
        _signals = signalRepository ?? throw new ArgumentNullException(nameof(signalRepository));
        _embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }





    /// <summary>
    ///     Lists the next batch of signals that have no vector — oldest first, within the supplied
    ///     bound — embeds each from its verbatim text, writes the vector back, and reports every skipped
    ///     record in the returned report. A non-positive bound processes nothing.
    /// </summary>
    /// <param name="maxResults">The maximum number of missing embeddings the run may process.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A report of what the run scanned, generated, and skipped, and of the model that produced the vectors.</returns>
    public async Task<SignalEmbeddingBackfillReport> BackfillSignalEmbeddingsAsync(int maxResults = 250, CancellationToken cancellationToken = default)
    {
        if (maxResults <= 0)
        {
            return new();
        }

        IReadOnlyList<Signal> pending = await _signals.ListSignalsMissingEmbeddingAsync(maxResults, cancellationToken).ConfigureAwait(false);

        int generated = 0;
        int skipped = 0;

        foreach (Signal signal in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // The embedder fails open: it yields null instead of throwing, so a skipped signal is a count
            // and never an interruption of the run.
            float[]? embedding = await _embedder.TryEmbedAsync(signal.SignalText, cancellationToken).ConfigureAwait(false);
            if (embedding is not { Length: > 0 })
            {
                skipped++;
                _logger.LogInformation("Signal {RecordId} yielded no embedding; the record keeps its empty Embedding column.", signal.Id);
                continue;
            }

            bool saved = await _signals.SaveSignalEmbeddingAsync(signal.Id, embedding, cancellationToken).ConfigureAwait(false);
            if (!saved)
            {
                // Another writer filled the vector while this run was embedding it; the row is respected, never overwritten.
                skipped++;
                _logger.LogInformation("Signal {RecordId} was updated by another writer; its embedding was not overwritten.", signal.Id);
                continue;
            }

            generated++;
        }

        SignalEmbeddingBackfillReport report = new()
        {
                Scanned = pending.Count,
                Generated = generated,
                Skipped = skipped,
                EmbeddingModelId = _embedder.ModelId
        };

        _logger.LogInformation("Signal embedding backfill scanned {Scanned} signals: {Generated} vectors persisted by {ModelId}, {Skipped} skipped.", report.Scanned, report.Generated, report.EmbeddingModelId, report.Skipped);

        return report;
    }
}
